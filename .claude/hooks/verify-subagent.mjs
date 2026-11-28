// SubagentStop hook: a dev agent verifies its own side before returning, its report format is
// checked once, and a finished background run is closed in the progress record. Fails open.
import fs from 'node:fs';
import path from 'node:path';
import { checkStaleSides, updateState } from './check-runner.mjs';
import { traceHook } from './hook-trace-store.mjs';
import { readHookInput, readMainAgentType, repoRoot, writeJsonAtomic } from './lib.mjs';
import { MaxSummaryChars, parseOutcome, truncate } from './progress-model.mjs';
import { changedSince, currentBranch, describeFiles, readProgress, updateProgress } from './progress-store.mjs';
import { reportFromTranscript } from './subagent-report.mjs';
import { decideSubagentStop, findBackgroundRun, isMainSessionStop, reviewKindOfRun, sidesToCheck } from './subagent-gate.mjs';

const stateDir = path.join(repoRoot, '.claude', '.state');
const blocksFile = path.join(stateDir, 'subagent-blocks.json');
/** The hand-back is the last thing in the transcript; this tail is far more than a report needs. */
const TranscriptTailBytes = 256 * 1024;

const trace = { script: 'verify-subagent', input: {}, result: 'no result' };

try {
  await main();
} catch (error) {
  trace.result = `threw: ${error.message}`;
  console.log(JSON.stringify({ systemMessage: `verify-subagent skipped: ${error.message}` }));
}
traceHook(repoRoot, trace);

async function main() {
  const input = await readHookInput();
  trace.input = input;
  const agentType = input.agent_type ?? '';
  const agentId = input.agent_id ?? '';
  if (isMainSessionStop(agentType, readMainAgentType(repoRoot))) {
    trace.result = 'skipped: main-session agent type';
    return;
  }
  const report = readReport(input);
  const blocks = readJson(blocksFile);

  const failures = verifyOwnSide(agentType);
  const decision = decideSubagentStop({
    agentType,
    failures,
    blocks: blocks[agentId] ?? 0,
    stopHookActive: Boolean(input.stop_hook_active),
    report,
    teamAgent: isTeamAgent(agentType),
    reviewKind: reviewKindOfRun(readProgress(repoRoot, currentBranch(repoRoot)).entries, { agentId, agentType }),
  });

  if (decision.blocks > 0) {
    blocks[agentId] = decision.blocks;
  } else {
    delete blocks[agentId];
  }
  writeJsonAtomic(blocksFile, blocks);

  trace.result = decision.done
    ? closeBackgroundRun({ agentId, agentType, sessionId: input.session_id }, report)
    : 'blocked: agent keeps working';
  if (decision.output) {
    console.log(JSON.stringify(decision.output));
  }
}

/**
 * The agent's final report: `last_assistant_message` when the input has it, else the hand-back in the
 * subagent transcript (background runs carry only `agent_transcript_path`). Empty when unreadable: a missing
 * report never blocks or keeps a run open.
 */
function readReport(input) {
  if (typeof input.last_assistant_message === 'string' && input.last_assistant_message.trim()) {
    return input.last_assistant_message;
  }
  try {
    return reportFromTranscript(readTail(input.agent_transcript_path)) ?? '';
  } catch {
    return '';
  }
}

/** Last `TranscriptTailBytes` of a file, starting at a line boundary. */
function readTail(file) {
  const fd = fs.openSync(file, 'r');
  try {
    const size = fs.fstatSync(fd).size;
    const length = Math.min(size, TranscriptTailBytes);
    const buffer = Buffer.alloc(length);
    fs.readSync(fd, buffer, 0, length, size - length);
    const text = buffer.toString('utf8');
    return size > length ? text.slice(text.indexOf('\n') + 1) : text;
  } finally {
    fs.closeSync(fd);
  }
}

/** Runs the agent's stale sides under the build lock; returns failure texts. */
function verifyOwnSide(agentType) {
  return updateState(repoRoot, (state) => checkStaleSides(repoRoot, state, { select: (stale) => sidesToCheck(agentType, stale) }));
}

/** Team agents have a file in `.claude/agents/`; built-ins (Explore, general-purpose) do not. */
function isTeamAgent(agentType) {
  return /^[a-z][a-z0-9-]*$/.test(agentType) && fs.existsSync(path.join(repoRoot, '.claude', 'agents', `${agentType}.md`));
}

/** Returns the trace result: the closed entry's seq or why nothing matched. */
function closeBackgroundRun(run, report) {
  const branch = currentBranch(repoRoot);
  let result = `no match on ${branch}`;
  updateProgress(repoRoot, branch, (progress) => {
    const entry = findBackgroundRun(progress.entries, run);
    if (!entry) {
      return;
    }
    result = `closed seq ${entry.seq} on ${branch}`;
    const files = describeFiles(repoRoot, changedSince(repoRoot, entry.startSnapshot));
    Object.assign(entry, {
      status: 'completed',
      finishedAt: new Date().toISOString(),
      outcome: parseOutcome(report),
      summary: truncate(report, MaxSummaryChars),
      files,
    });
  });
  return result;
}

function readJson(file) {
  try {
    return JSON.parse(fs.readFileSync(file, 'utf8'));
  } catch {
    return {};
  }
}
