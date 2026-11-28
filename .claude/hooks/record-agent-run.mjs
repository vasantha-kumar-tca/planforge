// PostToolUse / PostToolUseFailure hook (Agent): closes the `started` entry of this subagent run.
// Matches by tool_use_id; falls back to the latest open entry with the same agent and description,
// then to appending a full entry. Fails open.
import { traceHook } from './hook-trace-store.mjs';
import { readHookInput, repoRoot } from './lib.mjs';
import { completeEntry, createStartedEntry, derivePhase, failEntry, renderPhaseNote, sameDescription } from './progress-model.mjs';
import { changedSince, currentBranch, describeFiles, nextSeq, readChecks, updateProgress } from './progress-store.mjs';

const trace = { script: 'record-agent-run', input: {}, result: 'no result' };

try {
  await main();
} catch (error) {
  trace.result = `threw: ${error.message}`;
  console.log(JSON.stringify({ systemMessage: `record-agent-run skipped: ${error.message}` }));
}
traceHook(repoRoot, trace);

async function main() {
  const input = await readHookInput();
  trace.input = input;
  const failed = input.hook_event_name === 'PostToolUseFailure' || Boolean(input.error);
  const branch = currentBranch(repoRoot);
  const checks = readChecks(repoRoot);
  const now = new Date().toISOString();

  const phase = updateProgress(
    repoRoot,
    branch,
    (progress) => {
      const knownEntries = progress.entries.length;
      const entry = findOrAppend(progress, input, now);
      trace.result = `${progress.entries.length > knownEntries ? 'appended' : 'closed'} seq ${entry.seq}`;
      const files = describeFiles(repoRoot, changedSince(repoRoot, entry.startSnapshot));
      const closed = failed
        ? failEntry(entry, { error: input.error, files, now })
        : completeEntry(entry, { toolResponse: input.tool_response, files, checks, now });
      progress.entries[progress.entries.indexOf(entry)] = closed;
      return derivePhase(progress.entries, checks);
    },
    { checks },
  );
  console.log(
    JSON.stringify({ hookSpecificOutput: { hookEventName: input.hook_event_name ?? 'PostToolUse', additionalContext: renderPhaseNote(phase) } }),
  );
}

function findOrAppend(progress, input, now) {
  const open = progress.entries.filter((entry) => entry.status === 'started');
  const toolInput = input.tool_input ?? {};
  const found =
    open.find((entry) => input.tool_use_id && entry.toolUseId === input.tool_use_id) ??
    open.findLast(
      (entry) =>
        entry.sessionId === input.session_id &&
        entry.agent === (toolInput.subagent_type ?? 'general-purpose') &&
        sameDescription(entry.description, toolInput.description),
    );
  if (found) {
    return found;
  }
  const entry = createStartedEntry({ seq: nextSeq(progress), input, startSnapshot: {}, now });
  progress.entries.push(entry);
  return entry;
}
