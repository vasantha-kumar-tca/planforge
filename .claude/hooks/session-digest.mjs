// SessionStart hook (startup|resume|clear|compact|fork): marks unfinished runs INTERRUPTED and
// injects a short progress digest (<= 2,400 chars). Fails open.
import { readHookInput, repoRoot } from './lib.mjs';
import { derivePhase, findInterrupted, renderDigest } from './progress-model.mjs';
import { changedSince, currentBranch, describeFiles, ensureCurrentSchema, readChecks, readProgress, updateProgress } from './progress-store.mjs';

try {
  await main();
} catch (error) {
  console.log(JSON.stringify({ systemMessage: `session-digest skipped: ${error.message}` }));
}

async function main() {
  const input = await readHookInput();
  const branch = currentBranch(repoRoot);
  const checks = readChecks(repoRoot);
  ensureCurrentSchema(repoRoot, branch);
  const flagged = findInterrupted(readProgress(repoRoot, branch).entries, input);

  const interrupted = flagged.length > 0 ? markInterrupted(branch, input, checks) : [];
  const progress = readProgress(repoRoot, branch);
  const digest = renderDigest({
    branch,
    plan: progress.plan,
    entries: progress.entries,
    phase: derivePhase(progress.entries, checks),
    interrupted,
    session: input,
  });
  console.log(JSON.stringify({ hookSpecificOutput: { hookEventName: 'SessionStart', additionalContext: digest } }));
}

/** Persists `interrupted` on stale `started` entries (locked) and returns display rows. */
function markInterrupted(branch, input, checks) {
  return updateProgress(
    repoRoot,
    branch,
    (progress) =>
      findInterrupted(progress.entries, input).map(({ entry, reason, mark }) => {
        if (mark) {
          entry.files = describeFiles(repoRoot, changedSince(repoRoot, entry.startSnapshot));
          entry.status = 'interrupted';
        }
        const files = (entry.status === 'background' ? describeFiles(repoRoot, changedSince(repoRoot, entry.startSnapshot)) : entry.files).top;
        return { entry: { ...entry }, reason, files };
      }),
    { checks },
  );
}
