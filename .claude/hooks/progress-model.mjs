// Pure logic of the zero-credit progress record: entries, phases, interrupted runs, digest.
// No file system, git, clock or process access: callers pass everything in.

export const SchemaVersion = 2;
export const MaxDigestChars = 2400;
export const MaxHookNoteChars = 200;
export const MaxSummaryChars = 300;
export const MaxChangedFiles = 10;
export const LargeResumeTokens = 150_000;
export const MaxRechecks = 2;

const stepByAgent = {
  'solution-architect': 'design',
  'ux-designer': 'ux',
  'backend-dev': 'build',
  'frontend-dev': 'build',
  'ai-agent-engineer': 'build',
  'test-engineer': 'test',
  'code-reviewer': 'review',
  'docs-sync': 'docs',
  'devex-engineer': 'devex',
};

const outcomeWords = ['DONE', 'BLOCKED', 'APPROVE', 'CHANGES'];

export function emptyProgress(branch) {
  return { schemaVersion: SchemaVersion, branch, plan: null, entries: [] };
}

export function stepOf(agent, description) {
  const step = stepByAgent[agent] ?? 'other';
  return step === 'ux' && /review/i.test(description ?? '') ? 'ux-review' : step;
}

const recheckPrefix = /^\s*(ux\s+)?re-check:/i;
const reviewPrefix = /^\s*(ux\s+)?review:/i;
const reviewerAgents = ['code-reviewer', 'ux-designer'];

/** Brief kind from the start of the brief (prompt) or the description: `recheck`, `review` or null. */
export function reviewKindOf(agent, description, prompt) {
  const texts = [prompt, description].map((text) => String(text ?? ''));
  if (texts.some((text) => recheckPrefix.test(text))) {
    return 'recheck';
  }
  return reviewerAgents.includes(agent) && texts.some((text) => reviewPrefix.test(text)) ? 'review' : null;
}

/** Outcome keyword from the first non-empty line of a report, or UNKNOWN. */
export function parseOutcome(text) {
  const first = String(text ?? '').split(/\r?\n/).find((line) => line.trim()) ?? '';
  return outcomeWords.find((word) => new RegExp(`\\b${word}\\b`).test(first.toUpperCase())) ?? 'UNKNOWN';
}

/** Text of an Agent tool response: a string, or an array of `{type:'text', text}` blocks. */
export function responseText(toolResponse) {
  const content = toolResponse?.content ?? toolResponse;
  if (typeof content === 'string') {
    return content;
  }
  return Array.isArray(content) ? content.map((block) => block?.text ?? '').join('\n') : '';
}

export function truncate(text, max) {
  const flat = String(text ?? '').replace(/\s+/g, ' ').trim();
  return flat.length <= max ? flat : `${flat.slice(0, max - 1)}…`;
}

/** First `docs/plans/*.md` path mentioned in text, or null. */
export function findPlanPath(text) {
  return /docs\/plans\/[\w.-]+\.md/.exec(String(text ?? ''))?.[0] ?? null;
}

/** A `started` entry from an Agent tool call (PreToolUse input). */
export function createStartedEntry({ seq, input, startSnapshot, viaPrompt = false, now }) {
  const toolInput = input.tool_input ?? {};
  const agent = toolInput.subagent_type ?? 'general-purpose';
  const description = truncate(toolInput.description ?? '', 120);
  return {
    seq,
    toolUseId: input.tool_use_id ?? '',
    sessionId: input.session_id ?? '',
    agentId: null,
    status: 'started',
    viaPrompt,
    at: now,
    finishedAt: null,
    agent,
    description,
    step: stepOf(agent, description),
    reviewKind: reviewKindOf(agent, description, toolInput.prompt),
    outcome: null,
    summary: '',
    model: '',
    tokens: 0,
    startSnapshot,
    files: { changed: 0, top: [] },
    checks: {},
  };
}

/** Closes an entry from a PostToolUse input; an async launch becomes `background`. */
export function completeEntry(entry, { toolResponse, files, checks, now }) {
  const text = responseText(toolResponse);
  if (toolResponse?.status === 'async_launched') {
    return { ...entry, status: 'background', agentId: toolResponse.agentId ?? toolResponse.agent_id ?? null };
  }
  return {
    ...entry,
    status: 'completed',
    agentId: toolResponse?.agentId ?? toolResponse?.agent_id ?? entry.agentId,
    finishedAt: now,
    outcome: parseOutcome(text),
    summary: truncate(text, MaxSummaryChars),
    model: toolResponse?.resolvedModel ?? entry.model,
    tokens: Number(toolResponse?.totalTokens) || 0,
    files: files ?? entry.files,
    checks: checks ?? entry.checks,
  };
}

export function failEntry(entry, { error, files, now }) {
  return {
    ...entry,
    status: 'failed',
    finishedAt: now,
    summary: truncate(error ?? 'tool failed', MaxSummaryChars),
    files: files ?? entry.files,
  };
}

/**
 * Entries that never finished.
 * `started` is flagged unless this is a compact in the same session (a run is then in progress).
 * `background` is flagged only on startup, resume or fork. `interrupted` stays flagged.
 * A later completed entry for the same agent clears it.
 * Returns [{ entry, reason, mark }]; `mark` means the store should set status `interrupted`.
 */
export function findInterrupted(entries, { source, session_id: sessionId }) {
  const flagged = [];
  for (const entry of entries) {
    const reason = interruptedReason(entry, source, sessionId);
    if (reason && !clearedLater(entries, entry)) {
      flagged.push({ entry, reason, mark: entry.status === 'started' });
    }
  }
  return flagged;
}

/**
 * One-time migration to schema 2: open `background` entries written before the SubagentStop close fix
 * can never be confirmed, so they are closed as `closed-legacy` (no outcome). Records at 2 are never touched,
 * so a real background run killed later (usage limit) stays INTERRUPTED however old it is.
 * Returns true when the record changed.
 */
export function migrateProgress(progress, now) {
  if (progress.schemaVersion >= SchemaVersion) {
    return false;
  }
  for (const entry of progress.entries ?? []) {
    if (entry.status === 'background') {
      Object.assign(entry, { status: 'closed-legacy', outcome: null, finishedAt: now, summary: 'closed by migration' });
    }
  }
  progress.schemaVersion = SchemaVersion;
  return true;
}

function interruptedReason(entry, source, sessionId) {
  if (entry.status === 'interrupted') {
    return entry.viaPrompt ? 'not run or interrupted (permission prompt)' : 'interrupted';
  }
  if (entry.status === 'started') {
    if (source === 'compact' && entry.sessionId === sessionId) {
      return null;
    }
    return entry.viaPrompt ? 'not run or interrupted (permission prompt)' : 'interrupted';
  }
  if (entry.status === 'background' && ['startup', 'resume', 'fork'].includes(source)) {
    return 'background run not confirmed finished';
  }
  return null;
}

function clearedLater(entries, entry) {
  return entries.some((other) => other.seq > entry.seq && other.agent === entry.agent && other.status === 'completed');
}

/**
 * Marks `started` entries of this session as `abandoned`. Call at Stop: a synchronous Agent call finishes inside
 * the turn, so one still `started` was denied (permission, classifier) and PostToolUse never fired.
 * Other sessions' entries are left alone. Returns the abandoned entries.
 */
export function abandonUnclosedStarts(entries, { sessionId, now }) {
  const abandoned = (entries ?? []).filter((entry) => entry.status === 'started' && sessionId && entry.sessionId === sessionId);
  for (const entry of abandoned) {
    Object.assign(entry, { status: 'abandoned', finishedAt: now, summary: 'Agent call never ran (denied or not executed)' });
  }
  return abandoned;
}

const doneStatuses = new Set(['completed']);
const runningStatuses = new Set(['started', 'background']);

/** True when a started entry's description is the Agent call's description (both cut to the stored length). */
export function sameDescription(entryDescription, inputDescription) {
  const wanted = truncate(inputDescription ?? '', 120);
  return wanted !== '' && truncate(entryDescription ?? '', 120) === wanted;
}

/** A build step: the dev agents, and devex-engineer for work under `.claude/**`. */
export const isBuildEntry = (entry) => entry.step === 'build' || entry.step === 'devex';

/**
 * Where the feature stands and what comes next. `checks` maps side to green|red|stale|n/a.
 * Interrupted entries are handled by the caller (they override `next`).
 * Runs still in flight (`started`, `background`) are not finished work: with nothing finished the
 * phase is `running`; otherwise they are named in `next`.
 */
export function derivePhase(entries, checks = {}) {
  const done = entries.filter((entry) => doneStatuses.has(entry.status));
  const running = entries.filter((entry) => runningStatuses.has(entry.status));
  if (done.length === 0 && running.length > 0) {
    return { phase: 'running', next: `wait for ${running.map((entry) => entry.agent).join(', ')} to finish` };
  }
  const last = (predicate) => done.findLastIndex(predicate);
  const isReview = (entry) => entry.reviewKind !== null && entry.step === 'review';
  const lastBuild = last(isBuildEntry);
  const lastReview = last(isReview);
  const redSides = Object.entries(checks).filter(([, state]) => state === 'red').map(([side]) => side);

  let result = classify(done, { lastBuild, lastReview, last, isReview });
  if (redSides.length > 0 && ['build', 'fix', 'test'].includes(result.phase)) {
    result = { ...result, next: `fix red checks (${redSides.join(', ')}), then ${result.next}` };
  }
  if (running.length > 0) {
    result = { ...result, next: `${result.next} (running: ${running.map((entry) => entry.agent).join(', ')})` };
  }
  return result;
}

function classify(done, { lastBuild, lastReview, last, isReview }) {
  if (done.length === 0) {
    return { phase: 'start', next: 'refine-backlog-item -> solution-architect' };
  }
  const lastDocs = last((entry) => entry.step === 'docs');
  const approved = lastReview >= 0 && done[lastReview].outcome === 'APPROVE' && lastBuild < lastReview;
  if (approved && lastDocs > lastReview) {
    return { phase: 'done', next: 'Gate 2 -> commit on request' };
  }
  if (approved) {
    return { phase: 'review-approved', next: 'docs-sync' };
  }
  if (lastBuild >= 0 && lastBuild > lastReview) {
    const hadReview = lastReview >= 0;
    const testedAfter = last((entry) => entry.step === 'test') > lastBuild;
    if (testedAfter) {
      return { phase: 'test', next: 'Review:' };
    }
    const next = hadReview ? `Re-check: (${recheckCount(done, lastReview)}/${MaxRechecks})` : 'test-engineer (if plan), else Review:';
    return { phase: hadReview ? 'fix' : 'build', next };
  }
  if (lastReview >= 0) {
    return { phase: 'review', next: `owner fixes -> Re-check: (${recheckCount(done, lastReview)}/${MaxRechecks})` };
  }
  return { phase: 'design', next: 'Gate 1 (ux-designer first for UI)' };
}

function recheckCount(done, lastReview) {
  const fullReview = done.findLastIndex((entry) => entry.reviewKind === 'review');
  const from = Math.max(fullReview, 0);
  return done.filter((entry, index) => index >= from && entry.reviewKind === 'recheck').length;
}

/** One-line recommendation to clear a large resumed session, or null when it does not apply. */
export function largeResumeLine({ source, context_tokens: tokens, estimated_cache_write_usd: usd }) {
  if (!['resume', 'fork'].includes(source) || !(tokens >= LargeResumeTokens) || typeof usd !== 'number') {
    return null;
  }
  return `Resumed ${Math.round(tokens / 1000)}k tokens (cache write ~$${usd.toFixed(2)}). Prefer /clear or a new session.`;
}

/** `phase -> next` note for PostToolUse, capped. */
export function renderPhaseNote(phase) {
  return truncate(`phase: ${phase.phase} -> ${phase.next}`, MaxHookNoteChars);
}

/**
 * The SessionStart digest, at most `maxChars`.
 * `interrupted` is [{ entry, reason, files }] where files are paths changed since the run started.
 */
export function renderDigest({ branch, plan, entries, phase, interrupted = [], session = {}, maxChars = MaxDigestChars }) {
  if (entries.length === 0) {
    return truncate(`Progress (${branch}): no recorded runs. phase: start -> ${phase.next}`, maxChars);
  }
  const lines = [`Progress (${branch}) · phase: ${phase.phase} · plan: ${plan ?? 'none'}`];
  for (const { entry, reason, files } of interrupted) {
    const changed = files.length > 0 ? `partial changes in ${files.slice(0, MaxChangedFiles).join(', ')}` : 'no file changes since start';
    lines.push(
      `INTERRUPTED: #${entry.seq} ${entry.agent} "${entry.description}" (${reason}). ` +
        `Next: re-brief ${entry.agent} to continue; ${changed}`,
    );
  }
  if (interrupted.length === 0) {
    lines.push(`Next: ${phase.next}`);
  }
  const large = largeResumeLine(session);
  if (large) {
    lines.push(large);
  }
  const fixed = lines.join('\n');
  const recent = entries.slice(-5).map(renderEntryLine);
  const body = recent.length > 0 ? `${fixed}\nRecent:\n${recent.join('\n')}` : fixed;
  return capLines(body, maxChars);
}

function renderEntryLine(entry) {
  const outcome = entry.outcome ?? entry.status;
  return `#${entry.seq} ${entry.agent} ${entry.step} ${outcome} - ${truncate(entry.description, 60)}`;
}

function capLines(text, maxChars) {
  if (text.length <= maxChars) {
    return text;
  }
  const lines = text.split('\n');
  while (lines.join('\n').length > maxChars && lines.length > 1) {
    lines.splice(lines.length - 1, 1);
  }
  const joined = lines.join('\n');
  return joined.length <= maxChars ? joined : truncate(joined, maxChars);
}

/** Markdown sheet for humans, rendered from the record. */
export function renderSheet({ branch, plan, entries, phase }) {
  const rows = entries.map(
    (entry) =>
      `| ${entry.seq} | ${entry.agent} | ${entry.step} | ${entry.status} | ${entry.outcome ?? ''} | ` +
      `${truncate(entry.description, 60).replace(/\|/g, '/')} |`,
  );
  return [
    `# Progress: ${branch}`,
    '',
    `Plan: ${plan ?? 'none'} · phase: ${phase.phase} · next: ${phase.next}`,
    '',
    '| # | Agent | Step | Status | Outcome | Description |',
    '|---|---|---|---|---|---|',
    ...rows,
    '',
  ].join('\n');
}

export const RecheckModel = 'sonnet';
export const RecheckEffort = 'low';
export const ReviewModel = 'opus';
const MaxGateReasonChars = 600;

const allow = (extra = {}) => ({ decision: 'allow', ...extra });
const deny = (reason) => ({ decision: 'deny', reason });

/**
 * Review gate decision for an Agent call (PreToolUse input). Returns { decision, reason?, updatedInput? }.
 * Gated: code-reviewer (needs a `Review:` or `Re-check:` brief) and ux-designer with a `UX review:`
 * or `UX re-check:` brief. Every other call is allowed without looking at progress or checks.
 * `loadProgress()` returns { entries, plan }; `checkStatus()` runs stale checks and returns { failures }.
 * Both are called lazily, so a plain Agent call never depends on them.
 */
export function decideReviewGate(input = {}, { loadProgress = () => ({ entries: [], plan: null }), checkStatus = () => ({ failures: [] }) } = {}) {
  const toolInput = input.tool_input ?? {};
  const agent = toolInput.subagent_type;
  const kind = reviewKindOf(agent, toolInput.description, toolInput.prompt);
  if (agent !== 'code-reviewer' && !(agent === 'ux-designer' && kind)) {
    return allow();
  }
  if (!kind) {
    return deny('A code-reviewer brief must start with "Review:" or "Re-check:".');
  }
  const { entries = [], plan = null } = loadProgress();
  const mine = entries.filter((entry) => entry.agent === agent && !['failed', 'abandoned'].includes(entry.status));
  return kind === 'recheck' ? decideRecheck(toolInput, mine) : decideReview(agent, toolInput, { entries, plan, mine, checkStatus });
}

function decideRecheck(toolInput, mine) {
  if (!/findings to re-check:/i.test(String(toolInput.prompt ?? ''))) {
    return deny('A Re-check: brief must contain "Findings to re-check:" and list only those findings.');
  }
  const lastReview = mine.findLastIndex((entry) => entry.reviewKind === 'review');
  if (lastReview < 0) {
    return deny('A Re-check: needs a prior Review: on this branch; start with Review:.');
  }
  const sinceReview = mine.slice(lastReview + 1);
  const count = sinceReview.filter((entry) => entry.reviewKind === 'recheck').length;
  const updatedInput = { ...toolInput, model: RecheckModel, effort: RecheckEffort };
  if (count >= MaxRechecks) {
    return { decision: 'ask', reason: `Re-check ${count + 1} after ${MaxRechecks} re-checks: the user decides whether to continue.`, updatedInput };
  }
  return allow({ updatedInput });
}

function decideReview(agent, toolInput, { entries, plan, mine, checkStatus }) {
  const missing = incompleteStep(entries, plan);
  if (missing) {
    return deny(`Feature is not complete: ${missing}. Finish it before Review:.`);
  }
  const { failures = [] } = checkStatus();
  if (failures.length > 0) {
    return deny(`Checks are red; fix them before Review:.\n${truncate(failures.join(' | '), MaxGateReasonChars)}`);
  }
  const updatedInput = agent === 'code-reviewer' ? { ...toolInput, model: ReviewModel } : undefined;
  if (mine.some((entry) => entry.reviewKind === 'review')) {
    return { decision: 'ask', reason: 'A Review: already ran on this branch: the user decides whether to review again.', ...(updatedInput ? { updatedInput } : {}) };
  }
  return allow(updatedInput ? { updatedInput } : {});
}

/** What is still missing before a review may start, or null when the feature is complete. */
function incompleteStep(entries, plan) {
  const done = entries.filter((entry) => doneStatuses.has(entry.status));
  const lastBuild = done.findLastIndex(isBuildEntry);
  if (lastBuild < 0) {
    return 'no completed build step is recorded';
  }
  if (done[lastBuild].outcome === 'BLOCKED') {
    return `the last build step (${done[lastBuild].agent}) is BLOCKED`;
  }
  // Tests are exempt only when every build step since the last Review: is devex-engineer's.
  const sinceReview = done.slice(done.findLastIndex((entry) => entry.agent === 'code-reviewer' && entry.reviewKind === 'review') + 1);
  const needsTests = plan && sinceReview.some((entry) => isBuildEntry(entry) && entry.step !== 'devex');
  if (needsTests && done.findLastIndex((entry) => entry.step === 'test') < lastBuild) {
    return 'test-engineer has not run since the last build step';
  }
  return null;
}
