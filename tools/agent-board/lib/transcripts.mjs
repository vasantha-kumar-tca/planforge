// Reads Claude Code's local transcripts for this project, read-only, and turns them into a
// simple event stream the board can render.
//
// Layout (Claude Code internal format, not a public API, so parsing is defensive):
//   ~/.claude/projects/<project-slug>/<sessionId>.jsonl                      main conversation
//   ~/.claude/projects/<project-slug>/<sessionId>/subagents/agent-<id>.jsonl  one file per subagent run
//   ~/.claude/projects/<project-slug>/<sessionId>/subagents/agent-<id>.meta.json  agentType, description, finished
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';

const MaxTextLength = 6000;
const MaxPreviewLength = 100;
const PreviewReadBytes = 24_576;
const VerificationFailedMarker = 'Automatic verification failed';
const sessionMetaCache = new Map(); // sessionId -> { key, title, preview }

export function projectTranscriptDir(repoRoot) {
  const slug = path.resolve(repoRoot).replace(/[^A-Za-z0-9]/g, '-');
  return path.join(os.homedir(), '.claude', 'projects', slug);
}

/** Sessions for this project, newest first. */
export function listSessions(transcriptDir) {
  if (!fs.existsSync(transcriptDir)) {
    return [];
  }
  return fs
    .readdirSync(transcriptDir)
    .filter((file) => file.endsWith('.jsonl'))
    .map((file) => {
      const id = file.slice(0, -'.jsonl'.length);
      const filePath = path.join(transcriptDir, file);
      const stat = fs.statSync(filePath);
      const meta = readSessionMeta(transcriptDir, id, filePath, stat);
      return { id, title: meta.title, preview: meta.preview, updatedAt: stat.mtimeMs, sizeBytes: stat.size };
    })
    .sort((a, b) => b.updatedAt - a.updatedAt);
}

function readSessionMeta(transcriptDir, sessionId, filePath, stat) {
  const cacheKey = `${filePath}:${stat.mtimeMs}:${stat.size}`;
  const cached = sessionMetaCache.get(sessionId);
  if (cached?.key === cacheKey) {
    return cached;
  }
  const fileTitle = readTitle(transcriptDir, sessionId);
  const { title: inlineTitle, preview } = readTranscriptSnippet(filePath);
  const meta = { key: cacheKey, title: fileTitle ?? inlineTitle ?? null, preview };
  sessionMetaCache.set(sessionId, meta);
  return meta;
}

function readTitle(transcriptDir, sessionId) {
  try {
    const json = JSON.parse(fs.readFileSync(path.join(transcriptDir, sessionId, 'custom-title.json'), 'utf8'));
    return json.customTitle ?? json.title ?? null;
  } catch {
    return null;
  }
}

/** Reads the start of a session transcript to find a custom title or the first human prompt. */
function readTranscriptSnippet(filePath) {
  let title = null;
  let preview = null;
  let handle;
  try {
    handle = fs.openSync(filePath, 'r');
    const buffer = Buffer.alloc(PreviewReadBytes);
    const bytesRead = fs.readSync(handle, buffer, 0, buffer.length, 0);
    const lines = buffer.toString('utf8', 0, bytesRead).split('\n');
    for (const line of lines) {
      if (!line.trim()) continue;
      const entry = parseJsonLine(line);
      if (!entry) continue;
      if (entry.type === 'custom-title' && typeof entry.customTitle === 'string' && entry.customTitle.trim()) {
        title = entry.customTitle.trim();
      }
      if (!preview && entry.type === 'user' && !entry.isMeta && entry.origin?.kind !== 'peer') {
        const text = cleanHumanText(textOf(entry.message?.content));
        if (text && !text.includes(VerificationFailedMarker)) {
          const flat = text.replace(/\s+/g, ' ').trim();
          preview = flat.length > MaxPreviewLength ? `${flat.slice(0, MaxPreviewLength - 1)}…` : flat;
        }
      }
      if (title && preview) break;
    }
  } catch {
    // Unreadable or partial transcript; leave fields null.
  } finally {
    if (handle !== undefined) fs.closeSync(handle);
  }
  return { title, preview };
}

/**
 * Incrementally tails one session: the main transcript plus every subagent transcript.
 * poll() returns only the events that appeared since the previous poll.
 */
export class SessionTail {
  #files = new Map(); // filePath -> { offset, remainder, run }
  #seenUsage = new Set();
  #finishedRuns = new Set();
  #eventCount = 0;
  events = [];

  constructor(transcriptDir, sessionId, mainAgent) {
    this.transcriptDir = transcriptDir;
    this.sessionId = sessionId;
    this.mainAgent = mainAgent;
  }

  poll() {
    const fresh = [];
    this.#track(path.join(this.transcriptDir, `${this.sessionId}.jsonl`), { id: 'main', agent: this.mainAgent, isMain: true });
    this.#discoverSubagents(fresh);

    for (const [filePath, state] of this.#files) {
      for (const entry of this.#readNewEntries(filePath, state)) {
        fresh.push(...this.#normalize(entry, state.run));
      }
    }
    this.#detectFinishedRuns(fresh);

    fresh.sort((a, b) => a.ts - b.ts);
    this.events.push(...fresh);
    return fresh;
  }

  #track(filePath, run) {
    if (!this.#files.has(filePath) && fs.existsSync(filePath)) {
      this.#files.set(filePath, { offset: 0, remainder: '', run });
    }
  }

  #discoverSubagents(fresh) {
    const dir = path.join(this.transcriptDir, this.sessionId, 'subagents');
    if (!fs.existsSync(dir)) {
      return;
    }
    for (const file of fs.readdirSync(dir).filter((f) => f.endsWith('.jsonl'))) {
      const filePath = path.join(dir, file);
      if (this.#files.has(filePath)) {
        continue;
      }
      const runId = file.slice(0, -'.jsonl'.length);
      const meta = readJson(path.join(dir, `${runId}.meta.json`)) ?? {};
      const run = {
        id: runId,
        agent: meta.agentType ?? 'unknown',
        title: meta.description ?? runId,
        toolUseId: meta.toolUseId ?? null,
        metaPath: path.join(dir, `${runId}.meta.json`),
        isMain: false,
      };
      this.#files.set(filePath, { offset: 0, remainder: '', run });
      fresh.push(this.#event(firstTimestamp(filePath), run, 'run-start', { title: run.title, toolUseId: run.toolUseId }));
    }
  }

  #detectFinishedRuns(fresh) {
    for (const { run } of this.#files.values()) {
      if (run.isMain || this.#finishedRuns.has(run.id)) {
        continue;
      }
      const meta = readJson(run.metaPath);
      if (meta?.finished) {
        this.#finishedRuns.add(run.id);
        const lastTs = this.events.concat(fresh).filter((e) => e.run === run.id).reduce((max, e) => Math.max(max, e.ts), 0);
        fresh.push(this.#event(lastTs || Date.now(), run, 'run-end', { toolUseId: run.toolUseId }));
      }
    }
  }

  #readNewEntries(filePath, state) {
    const size = fs.statSync(filePath).size;
    if (size <= state.offset) {
      return [];
    }
    const handle = fs.openSync(filePath, 'r');
    try {
      const buffer = Buffer.alloc(size - state.offset);
      fs.readSync(handle, buffer, 0, buffer.length, state.offset);
      state.offset = size;
      const lines = (state.remainder + buffer.toString('utf8')).split('\n');
      state.remainder = lines.pop() ?? '';
      return lines.filter((line) => line.trim()).map(parseJsonLine).filter(Boolean);
    } finally {
      fs.closeSync(handle);
    }
  }

  #normalize(entry, run) {
    const ts = Date.parse(entry.timestamp ?? '') || Date.now();
    const content = entry.message?.content;

    if (entry.type === 'system' && entry.subtype === 'stop_hook_summary') {
      return [this.#event(ts, run, 'stop-check', { blocked: Boolean(entry.preventedContinuation) })];
    }
    if (entry.type === 'user') {
      return this.#normalizeUser(entry, run, ts, content);
    }
    if (entry.type === 'assistant' && Array.isArray(content)) {
      return this.#normalizeAssistant(entry, run, ts, content);
    }
    return [];
  }

  #normalizeUser(entry, run, ts, content) {
    const events = [];
    if (Array.isArray(content)) {
      for (const block of content.filter((b) => b.type === 'tool_result')) {
        const text = truncate(blockText(block.content));
        events.push(this.#event(ts, run, 'result', { toolUseId: block.tool_use_id, text, isError: Boolean(block.is_error) }));
      }
    }
    const isPeerReport = run.isMain && entry.origin?.kind === 'peer';
    if (isPeerReport && typeof entry.origin.handbackReportText === 'string' && typeof entry.origin.from === 'string') {
      // A subagent's final report, delivered to the main session. `from` is the subagent's id, which is its run id.
      events.push(this.#event(ts, run, 'report', { fromRun: `agent-${entry.origin.from}`, text: truncate(entry.origin.handbackReportText.trim()) }));
    }
    const text = cleanHumanText(textOf(content));
    if (!text) {
      return events;
    }
    // A peer's report may quote the marker; only the hook's own message is a real build alarm.
    if (!isPeerReport && text.includes(VerificationFailedMarker)) {
      events.push(this.#event(ts, run, 'check-failed', { text: truncate(text) }));
    } else if (!run.isMain && !entry.isMeta) {
      events.push(this.#event(ts, run, 'brief', { text: truncate(text) }));
    } else if (run.isMain && entry.origin?.kind === 'human') {
      events.push(this.#event(ts, run, 'human', { text: truncate(text) }));
    }
    return events;
  }

  #normalizeAssistant(entry, run, ts, content) {
    const events = [];
    const message = entry.message;
    const usageKey = `${run.id}:${message.id ?? entry.requestId ?? entry.uuid}`;
    if (message.usage && !this.#seenUsage.has(usageKey)) {
      this.#seenUsage.add(usageKey);
      events.push(this.#event(ts, run, 'usage', {
        model: message.model ?? null,
        input: message.usage.input_tokens ?? 0,
        output: message.usage.output_tokens ?? 0,
        cacheRead: message.usage.cache_read_input_tokens ?? 0,
        cacheWrite: message.usage.cache_creation_input_tokens ?? 0,
      }));
    }
    for (const block of content) {
      if (block.type === 'thinking' && entry.thinkingDurationMs > 1500) {
        events.push(this.#event(ts, run, 'thought', { ms: entry.thinkingDurationMs }));
      } else if (block.type === 'text' && block.text?.trim()) {
        events.push(this.#event(ts, run, 'say', { text: truncate(block.text.trim()) }));
      } else if (block.type === 'tool_use') {
        events.push(this.#toolEvent(ts, run, block));
      }
    }
    return events;
  }

  #toolEvent(ts, run, block) {
    const input = block.input ?? {};
    if (run.isMain && (block.name === 'Agent' || block.name === 'Task')) {
      return this.#event(ts, run, 'delegate', {
        toolUseId: block.id,
        assignee: input.subagent_type ?? 'general-purpose',
        title: input.description ?? 'Task',
        brief: truncate(input.prompt ?? ''),
      });
    }
    return this.#event(ts, run, 'tool', {
      toolUseId: block.id,
      name: block.name,
      summary: summarizeTool(block.name, input),
      label: friendlyToolLabel(block.name, input),
      file: input.file_path ?? input.notebook_path ?? null,
      edit: editDetails(block.name, input),
    });
  }

  #event(ts, run, kind, data) {
    this.#eventCount += 1;
    return { id: `${this.sessionId}:${this.#eventCount}`, ts, run: run.id, agent: run.agent, runTitle: run.title ?? null, kind, ...data };
  }
}

function summarizeTool(name, input) {
  const pick = {
    Bash: input.command,
    PowerShell: input.command,
    Read: input.file_path,
    Edit: input.file_path,
    MultiEdit: input.file_path,
    Write: input.file_path,
    NotebookEdit: input.notebook_path,
    Grep: input.pattern && `${input.pattern}${input.path ? ` in ${input.path}` : ''}`,
    Glob: input.pattern,
    WebFetch: input.url,
    WebSearch: input.query,
    Skill: input.skill,
    AskUserQuestion: input.questions?.map((q) => q.question).join(' / '),
  }[name];
  return truncate(String(pick ?? JSON.stringify(input)), 400);
}

const MaxLabelLength = 60;
// Drive letters (C:\, C:/), /Users/... and /home/... up to the next space or quote.
const AbsolutePath = /(?:[A-Za-z]:[\\/]|\/(?:Users|home)\/)[^\s'"`]*/g;

/**
 * A short, human sentence for status bubbles. Unlike `summary` (raw input, shown in the terminal
 * view) it never contains absolute paths or full commands.
 */
function friendlyToolLabel(name, input) {
  const file = (value) => lastSegment(value) ?? 'a file';
  // Free text (a description, a search pattern) may mention paths; keep only their last segment.
  const withoutPaths = (value) => String(value).replace(AbsolutePath, (path) => lastSegment(path) ?? '');
  const label = {
    Bash: () => withoutPaths(input.description || 'Running a command'),
    PowerShell: () => withoutPaths(input.description || 'Running a command'),
    Read: () => `Reading ${file(input.file_path)}`,
    Edit: () => `Editing ${file(input.file_path)}`,
    MultiEdit: () => `Editing ${file(input.file_path)}`,
    Write: () => `Writing ${file(input.file_path)}`,
    NotebookEdit: () => `Editing ${file(input.notebook_path)}`,
    Grep: () => `Searching for ${withoutPaths(input.pattern ?? 'text')}`,
    Glob: () => `Searching for ${withoutPaths(input.pattern ?? 'files')}`,
    Skill: () => `Using ${input.skill ?? 'a skill'}`,
    Agent: () => `Briefing ${input.subagent_type ?? 'a helper'}`,
    Task: () => `Briefing ${input.subagent_type ?? 'a helper'}`,
    AskUserQuestion: () => 'Asking a question',
  }[name];
  return truncate(String(label ? label() : name), MaxLabelLength);
}

function lastSegment(value) {
  return String(value ?? '').split(/[\\/]/).filter(Boolean).at(-1);
}

function editDetails(name, input) {
  if (name === 'Edit') {
    return [{ before: truncate(input.old_string ?? '', 3000), after: truncate(input.new_string ?? '', 3000) }];
  }
  if (name === 'MultiEdit' && Array.isArray(input.edits)) {
    return input.edits.map((e) => ({ before: truncate(e.old_string ?? '', 1500), after: truncate(e.new_string ?? '', 1500) }));
  }
  if (name === 'Write') {
    return [{ before: '', after: truncate(input.content ?? '', 3000) }];
  }
  return null;
}

function textOf(content) {
  if (typeof content === 'string') {
    return content;
  }
  if (Array.isArray(content)) {
    return content.filter((b) => b.type === 'text').map((b) => b.text).join('\n');
  }
  return '';
}

function blockText(content) {
  if (typeof content === 'string') {
    return content;
  }
  if (Array.isArray(content)) {
    return content.map((b) => (b.type === 'text' ? b.text : `[${b.type}]`)).join('\n');
  }
  return '';
}

function cleanHumanText(text) {
  return text
    .replace(/<system-reminder>[\s\S]*?<\/system-reminder>/g, '')
    .replace(/<(command|local-command)[\s\S]*?<\/\1[^>]*>/g, '')
    .trim();
}

function truncate(text, max = MaxTextLength) {
  return text.length > max ? `${text.slice(0, max)}\n… (${text.length - max} more characters)` : text;
}

function parseJsonLine(line) {
  try {
    return JSON.parse(line);
  } catch {
    return null;
  }
}

function readJson(filePath) {
  try {
    return JSON.parse(fs.readFileSync(filePath, 'utf8'));
  } catch {
    return null;
  }
}

function firstTimestamp(filePath) {
  try {
    const firstLine = fs.readFileSync(filePath, 'utf8').split('\n', 1)[0];
    return Date.parse(JSON.parse(firstLine).timestamp) || Date.now();
  } catch {
    return Date.now();
  }
}
