import assert from 'node:assert/strict';
import { test } from 'node:test';
import {
  MaxDigestChars,
  completeEntry,
  createStartedEntry,
  decideReviewGate,
  derivePhase,
  failEntry,
  findInterrupted,
  findPlanPath,
  migrateProgress,
  SchemaVersion,
  largeResumeLine,
  parseOutcome,
  renderDigest,
  renderPhaseNote,
  reviewKindOf,
  stepOf,
} from '../progress-model.mjs';

let seq = 0;
const entry = (agent, step, extra = {}) => ({
  seq: ++seq, toolUseId: `t${seq}`, sessionId: 's1', agentId: null, status: 'completed', viaPrompt: false,
  agent, description: `${agent} work`, step, reviewKind: null, outcome: 'DONE', summary: '', files: { changed: 0, top: [] },
  ...extra,
});
const review = (outcome, kind = 'review') => entry('code-reviewer', 'review', { reviewKind: kind, outcome });

test('derivePhase follows the phase table', () => {
  const cases = [
    [[], 'start'],
    [[entry('solution-architect', 'design')], 'design'],
    [[entry('solution-architect', 'design'), entry('backend-dev', 'build')], 'build'],
    [[entry('backend-dev', 'build'), entry('test-engineer', 'test')], 'test'],
    [[entry('backend-dev', 'build'), review('CHANGES')], 'review'],
    [[entry('backend-dev', 'build'), review('CHANGES'), entry('backend-dev', 'build')], 'fix'],
    [[entry('backend-dev', 'build'), review('APPROVE')], 'review-approved'],
    [[entry('backend-dev', 'build'), review('APPROVE'), entry('docs-sync', 'docs')], 'done'],
  ];
  for (const [entries, phase] of cases) {
    assert.equal(derivePhase(entries).phase, phase);
  }
});

test('derivePhase counts re-checks and flags red checks', () => {
  const entries = [entry('backend-dev', 'build'), review('CHANGES'), review('CHANGES', 'recheck')];
  assert.match(derivePhase(entries).next, /\(1\/2\)/);
  assert.match(derivePhase([entry('backend-dev', 'build')], { backend: 'red' }).next, /fix red checks \(backend\)/);
});

test('parseOutcome reads the first line', () => {
  const cases = [
    ['Outcome: DONE - ok\nFiles: x', 'DONE'],
    ['\nOutcome: BLOCKED - no ADR', 'BLOCKED'],
    ['Verdict: APPROVE', 'APPROVE'],
    ['changes requested', 'CHANGES'],
    ['hello', 'UNKNOWN'],
    ['', 'UNKNOWN'],
    [undefined, 'UNKNOWN'],
  ];
  for (const [text, expected] of cases) {
    assert.equal(parseOutcome(text), expected);
  }
});

test('stepOf and findPlanPath', () => {
  assert.equal(stepOf('ux-designer', 'UX review of x'), 'ux-review');
  assert.equal(stepOf('mystery', ''), 'other');
  assert.equal(findPlanPath('see docs/plans/x-y.md §6'), 'docs/plans/x-y.md');
  assert.equal(findPlanPath('none'), null);
});

test('createStartedEntry reads Agent tool input; reviewKind from the description prefix', () => {
  const made = createStartedEntry({
    seq: 3,
    input: { tool_use_id: 'u', session_id: 's', tool_input: { subagent_type: 'code-reviewer', description: 'Re-check: findings' } },
    startSnapshot: { a: 'x' },
    viaPrompt: true,
    now: 'T',
  });
  assert.deepEqual([made.status, made.reviewKind, made.viaPrompt, made.toolUseId], ['started', 'recheck', true, 'u']);
});

test('completeEntry, background launch and failEntry', () => {
  const started = createStartedEntry({ seq: 1, input: { tool_input: { subagent_type: 'backend-dev', description: 'x' } }, startSnapshot: {}, now: 'T' });
  const done = completeEntry(started, {
    toolResponse: { content: [{ type: 'text', text: 'Outcome: DONE - x' }], agentId: 'a1', resolvedModel: 'sonnet', totalTokens: 5 },
    now: 'T2',
  });
  assert.deepEqual([done.status, done.outcome, done.agentId, done.tokens], ['completed', 'DONE', 'a1', 5]);
  assert.equal(completeEntry(started, { toolResponse: { status: 'async_launched', agentId: 'a2' }, now: 'T2' }).status, 'background');
  const failed = failEntry(started, { error: 'boom', now: 'T2' });
  assert.deepEqual([failed.status, failed.summary], ['failed', 'boom']);
});

test('findInterrupted per source and session', () => {
  const started = entry('frontend-dev', 'build', { status: 'started', sessionId: 's1' });
  const flag = (entries, source, session = 's1') => findInterrupted(entries, { source, session_id: session }).length;
  assert.equal(flag([started], 'compact'), 0, 'same-session compact is a run in progress');
  assert.equal(flag([started], 'compact', 's2'), 1);
  for (const source of ['startup', 'resume', 'clear', 'fork']) {
    assert.equal(flag([started], source), 1, source);
  }
  assert.equal(flag([entry('x', 'build', { status: 'completed' })], 'startup'), 0);
});

test('findInterrupted: background, viaPrompt, interrupted persistence, later completion', () => {
  const background = entry('ai-agent-engineer', 'build', { status: 'background' });
  assert.equal(findInterrupted([background], { source: 'startup', session_id: 's' }).length, 1);
  assert.equal(findInterrupted([background], { source: 'clear', session_id: 's' }).length, 0);
  assert.equal(findInterrupted([background], { source: 'compact', session_id: 's' }).length, 0);

  const prompt = entry('backend-dev', 'build', { status: 'started', viaPrompt: true });
  const [flagged] = findInterrupted([prompt], { source: 'startup', session_id: 's' });
  assert.match(flagged.reason, /permission prompt/);
  assert.equal(flagged.mark, true);

  const old = entry('backend-dev', 'build', { status: 'interrupted' });
  assert.equal(findInterrupted([old], { source: 'compact', session_id: 's' })[0].mark, false);
  assert.equal(findInterrupted([old, entry('backend-dev', 'build')], { source: 'startup', session_id: 's' }).length, 0);
});

test('largeResumeLine needs resume/fork, >= 150k and the cost field', () => {
  const base = { source: 'resume', context_tokens: 182_000, estimated_cache_write_usd: 1.14 };
  assert.match(largeResumeLine(base), /182k.*\$1\.14.*\/clear/);
  assert.ok(largeResumeLine({ ...base, source: 'fork' }));
  assert.equal(largeResumeLine({ ...base, context_tokens: 149_999 }), null);
  assert.ok(largeResumeLine({ ...base, context_tokens: 150_000 }));
  assert.equal(largeResumeLine({ ...base, source: 'startup' }), null);
  assert.equal(largeResumeLine({ source: 'resume', context_tokens: 200_000 }), null);
});

test('renderDigest: empty, interrupted, large resume, cap', () => {
  const phase = { phase: 'build', next: 'Review:' };
  assert.equal(renderDigest({ branch: 'b', entries: [], phase: { phase: 'start', next: 'x' } }).split('\n').length, 1);

  const stuck = entry('frontend-dev', 'build', { status: 'interrupted', description: 'Build step 4' });
  const text = renderDigest({
    branch: 'feat/x', plan: 'docs/plans/x.md', entries: [stuck], phase,
    interrupted: [{ entry: stuck, reason: 'interrupted', files: ['src/a.ts (+1/-0)'] }],
    session: { source: 'resume', context_tokens: 182_000, estimated_cache_write_usd: 1.14 },
  });
  assert.match(text, /INTERRUPTED: #\d+ frontend-dev "Build step 4"/);
  assert.match(text, /re-brief frontend-dev/);
  assert.match(text, /src\/a\.ts/);
  assert.match(text, /Prefer \/clear/);

  const many = Array.from({ length: 50 }, (_, i) => entry('backend-dev', 'build', { description: `${'d'.repeat(300)}${i}` }));
  const files = Array.from({ length: 10 }, (_, i) => `src/${'p'.repeat(300)}${i}.cs`);
  const capped = renderDigest({ branch: 'b', entries: many, phase, interrupted: many.slice(0, 20).map((e) => ({ entry: e, reason: 'interrupted', files })) });
  assert.ok(capped.length <= MaxDigestChars);
});

test('renderPhaseNote is capped at 200 chars', () => {
  assert.ok(renderPhaseNote({ phase: 'x', next: 'n'.repeat(500) }).length <= 200);
});

test('derivePhase: devex-engineer work is a build step', () => {
  const phase = (entries) => derivePhase(entries).phase;
  assert.equal(phase([entry('devex-engineer', 'devex')]), 'build');
  assert.equal(phase([entry('devex-engineer', 'devex'), review('CHANGES')]), 'review');
  assert.equal(phase([entry('devex-engineer', 'devex'), review('APPROVE')]), 'review-approved');
  assert.equal(phase([entry('devex-engineer', 'devex'), review('CHANGES'), entry('devex-engineer', 'devex')]), 'fix');
});

test('derivePhase: runs in flight are not "start"; failed runs are not work', () => {
  const background = entry('devex-engineer', 'devex', { status: 'background', outcome: null });
  const running = derivePhase([background]);
  assert.equal(running.phase, 'running');
  assert.match(running.next, /devex-engineer/);
  assert.equal(derivePhase([entry('devex-engineer', 'devex', { status: 'started', outcome: null })]).phase, 'running');
  const withDone = derivePhase([entry('backend-dev', 'build'), background]);
  assert.equal(withDone.phase, 'build');
  assert.match(withDone.next, /running: devex-engineer/);
  assert.equal(derivePhase([entry('devex-engineer', 'devex', { status: 'failed' })]).phase, 'start');
});

test('reviewKindOf reads the brief or the description; only reviewers get `review`', () => {
  assert.equal(reviewKindOf('code-reviewer', 'x', 'Review: plan step 2'), 'review');
  assert.equal(reviewKindOf('code-reviewer', 'Review: x', 'plain'), 'review');
  assert.equal(reviewKindOf('code-reviewer', 'x', '  Re-check: findings'), 'recheck');
  assert.equal(reviewKindOf('ux-designer', 'x', 'UX review: screens'), 'review');
  assert.equal(reviewKindOf('ux-designer', 'x', 'UX re-check: findings'), 'recheck');
  assert.equal(reviewKindOf('backend-dev', 'x', 'Review: not a reviewer'), null);
  assert.equal(reviewKindOf('code-reviewer', undefined, undefined), null);
});

// ---- review gate ----

const brief = (agent, prompt, extra = {}) => ({ tool_input: { subagent_type: agent, description: 'd', prompt, model: 'haiku', ...extra } });
const built = [entry('backend-dev', 'build'), entry('test-engineer', 'test')];
const deps = (entries, { plan = 'docs/plans/x.md', failures = [], onChecks = () => {} } = {}) => ({
  loadProgress: () => ({ entries, plan }),
  checkStatus: () => {
    onChecks();
    return { failures };
  },
});
const gate = (agent, prompt, entries, options) => decideReviewGate(brief(agent, prompt), deps(entries, options));

test('gate: plain Agent calls are allowed without touching progress or checks', () => {
  const explode = { loadProgress: () => { throw new Error('no progress'); }, checkStatus: () => { throw new Error('no checks'); } };
  for (const input of [{}, brief(undefined, 'anything'), brief('backend-dev', 'Review: x'), brief('general-purpose', 'x'), brief('ux-designer', 'design the flow')]) {
    assert.deepEqual(decideReviewGate(input, explode), { decision: 'allow' });
  }
  assert.deepEqual(decideReviewGate({ tool_input: null }, explode), { decision: 'allow' });
});

test('gate: code-reviewer brief needs a Review:/Re-check: prefix', () => {
  const result = gate('code-reviewer', 'please look at it', built);
  assert.equal(result.decision, 'deny');
  assert.match(result.reason, /Review:/);
});

test('gate: Review: is denied until a build step is complete (naming the step)', () => {
  assert.match(gate('code-reviewer', 'Review: x', []).reason, /no completed build step/);
  assert.match(gate('code-reviewer', 'Review: x', [entry('backend-dev', 'build', { status: 'started' })]).reason, /no completed build step/);
  assert.match(gate('code-reviewer', 'Review: x', [entry('backend-dev', 'build', { outcome: 'BLOCKED' })]).reason, /BLOCKED/);
  assert.match(gate('code-reviewer', 'Review: x', [entry('backend-dev', 'build')]).reason, /test-engineer has not run/);
  const staleTest = [entry('test-engineer', 'test'), entry('backend-dev', 'build')];
  assert.match(gate('code-reviewer', 'Review: x', staleTest).reason, /test-engineer has not run/);
});

test('gate: tests are needed only with a plan and not after devex-engineer work', () => {
  assert.equal(gate('code-reviewer', 'Review: x', [entry('backend-dev', 'build')], { plan: null }).decision, 'allow');
  assert.equal(gate('code-reviewer', 'Review: x', [entry('devex-engineer', 'devex')]).decision, 'allow');
  const sinceReview = (...rest) => [entry('backend-dev', 'build'), entry('test-engineer', 'test'), review('CHANGES'), ...rest];
  const verdictOf = (entries) => gate('code-reviewer', 'Review: x', entries).decision;
  assert.equal(verdictOf(sinceReview(entry('devex-engineer', 'devex'))), 'ask', 'only devex work since the last Review: passes the tests rule (asks: a 2nd Review:)');
  assert.equal(verdictOf(sinceReview(entry('devex-engineer', 'devex'), entry('backend-dev', 'build'))), 'deny', 'a dev build step since the Review: needs tests');
  assert.equal(verdictOf([entry('backend-dev', 'build'), entry('devex-engineer', 'devex')]), 'deny', 'dev build step without tests, then devex');
});

test('gate: Review: runs checks only when the feature is complete, and red checks deny', () => {
  let ran = 0;
  gate('code-reviewer', 'Review: x', [], { onChecks: () => ran++ });
  assert.equal(ran, 0);
  const red = gate('code-reviewer', 'Review: x', built, { failures: ['backend check failed at "dotnet build"'], onChecks: () => ran++ });
  assert.equal(ran, 1);
  assert.equal(red.decision, 'deny');
  assert.match(red.reason, /dotnet build/);
  assert.ok(red.reason.length < 800);
  const huge = gate('code-reviewer', 'Review: x', built, { failures: ['x'.repeat(5000)] });
  assert.ok(huge.reason.length < 800);
});

test('gate: first Review: allows and pins Opus, echoing every input field', () => {
  const result = gate('code-reviewer', 'Review: x', built);
  assert.equal(result.decision, 'allow');
  assert.deepEqual(result.updatedInput, { subagent_type: 'code-reviewer', description: 'd', prompt: 'Review: x', model: 'opus' });
});

test('gate: a second Review: asks the user (after complete and green checks)', () => {
  const entries = [...built, review('CHANGES')];
  const second = gate('code-reviewer', 'Review: again', entries);
  assert.equal(second.decision, 'ask');
  assert.equal(second.updatedInput.model, 'opus');
  assert.equal(gate('code-reviewer', 'Review: again', [], {}).decision, 'deny', 'deny comes before ask');
  assert.equal(gate('code-reviewer', 'Review: again', entries, { failures: ['red'] }).decision, 'deny');
});

test('gate: Re-check: needs the findings list, runs on sonnet at low effort', () => {
  const entries = [...built, review('CHANGES')];
  assert.equal(gate('code-reviewer', 'Re-check: x', entries).decision, 'deny');
  const ok = gate('code-reviewer', 'Re-check: x\nFindings to re-check:\n1. a', entries);
  assert.equal(ok.decision, 'allow');
  assert.deepEqual(ok.updatedInput, {
    subagent_type: 'code-reviewer', description: 'd', prompt: 'Re-check: x\nFindings to re-check:\n1. a', model: 'sonnet', effort: 'low',
  });
});

test('gate: Re-check: does not run checks or need a complete feature', () => {
  let ran = 0;
  const result = gate('code-reviewer', 'Re-check:\nFindings to re-check: 1', [review('CHANGES')], { onChecks: () => ran++ });
  assert.deepEqual([result.decision, ran], ['allow', 0]);
});

test('gate: Re-check: needs a prior Review: on the branch (N1)', () => {
  const prompt = 'Re-check:\nFindings to re-check: 1';
  const failedReview = { ...review('CHANGES'), status: 'failed' };
  for (const entries of [[], built, [...built, failedReview], [...built, review('CHANGES', 'recheck')]]) {
    const result = gate('code-reviewer', prompt, entries);
    assert.equal(result.decision, 'deny');
    assert.match(result.reason, /prior Review:/);
  }
});

test('gate: the 3rd Re-check asks; the count restarts at a new Review:', () => {
  const prompt = 'Re-check:\nFindings to re-check: 1';
  const recheck = (outcome = 'CHANGES') => review(outcome, 'recheck');
  const decision = (entries) => gate('code-reviewer', prompt, entries).decision;
  assert.equal(decision([...built, review('CHANGES')]), 'allow');
  assert.equal(decision([...built, review('CHANGES'), recheck()]), 'allow');
  assert.equal(decision([...built, review('CHANGES'), recheck(), recheck()]), 'ask');
  assert.equal(decision([...built, review('CHANGES'), recheck(), recheck(), review('CHANGES'), recheck()]), 'allow');
  const failedOnes = [...built, review('CHANGES'), recheck(), { ...recheck(), status: 'failed' }];
  assert.equal(decision(failedOnes), 'allow', 'failed runs do not count');
  assert.equal(gate('code-reviewer', prompt, [...built, review('CHANGES'), recheck(), recheck()]).updatedInput.effort, 'low');
});

test('gate: ux-designer is gated only with UX review prefixes', () => {
  assert.equal(gate('ux-designer', 'UX review: screens', []).decision, 'deny');
  const ok = gate('ux-designer', 'UX review: screens', built);
  assert.deepEqual([ok.decision, ok.updatedInput], ['allow', undefined]);
  assert.match(gate('ux-designer', 'UX re-check:\nFindings to re-check: 1', built).reason, /prior Review:/);
  const uxReview = entry('ux-designer', 'review', { reviewKind: 'review', outcome: 'CHANGES' });
  const recheck = gate('ux-designer', 'UX re-check:\nFindings to re-check: 1', [...built, uxReview]);
  assert.deepEqual([recheck.decision, recheck.updatedInput.model, recheck.updatedInput.effort], ['allow', 'sonnet', 'low']);
  assert.equal(gate('ux-designer', 'UX re-check: x', [...built, uxReview]).decision, 'deny');
});

test('gate: errors from progress or checks propagate to the script (which denies)', () => {
  assert.throws(() => decideReviewGate(brief('code-reviewer', 'Review: x'), { loadProgress: () => { throw new Error('boom'); } }), /boom/);
  assert.throws(() => decideReviewGate(brief('code-reviewer', 'Review: x'), { loadProgress: () => ({ entries: built }), checkStatus: () => { throw new Error('bad'); } }), /bad/);
});

test('migration closes open v1 background entries once as closed-legacy and is idempotent', () => {
  const open = entry('devex-engineer', 'devex', { status: 'background', outcome: null, at: '2026-01-01T08:00:00.000Z' });
  const done = entry('backend-dev', 'build');
  const record = { schemaVersion: 1, entries: [open, done] };
  assert.equal(migrateProgress(record, 'T'), true);
  assert.equal(SchemaVersion, 2);
  assert.equal(record.schemaVersion, 2);
  assert.deepEqual([open.status, open.outcome, open.summary, open.finishedAt], ['closed-legacy', null, 'closed by migration', 'T']);
  assert.equal(done.status, 'completed');
  assert.equal(migrateProgress(record, 'T2'), false);
  assert.equal(open.finishedAt, 'T');
  assert.equal(migrateProgress({ entries: [] }, 'T'), true, 'no version counts as v1');
});

test('closed-legacy is ignored; a v2 background entry stays INTERRUPTED however old', () => {
  const legacy = entry('devex-engineer', 'devex', { status: 'closed-legacy', outcome: null });
  assert.equal(findInterrupted([legacy], { source: 'startup', session_id: 's1' }).length, 0);
  assert.equal(derivePhase([legacy]).phase, 'start');
  const old = entry('devex-engineer', 'devex', { status: 'background', outcome: null, at: '2026-01-01T00:00:00.000Z' });
  assert.equal(findInterrupted([old], { source: 'startup', session_id: 's1' }).length, 1);
  assert.equal(derivePhase([old]).phase, 'running');
});

test('completeEntry reads agent_id when the launch response uses it', () => {
  const started = createStartedEntry({ seq: 1, input: { tool_input: {} }, startSnapshot: {}, now: 'T' });
  assert.equal(completeEntry(started, { toolResponse: { status: 'async_launched', agent_id: 'z' }, now: 'T' }).agentId, 'z');
});
