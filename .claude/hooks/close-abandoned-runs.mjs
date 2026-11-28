// Stop hook: marks this session's still-`started` Agent entries `abandoned`. A denied Agent call (permission
// prompt refused, classifier, rule) never fires PostToolUse, and a synchronous call ends inside the turn,
// so at Stop an open `started` entry never ran. Fails open.
import { traceHook } from './hook-trace-store.mjs';
import { readHookInput, repoRoot } from './lib.mjs';
import { abandonUnclosedStarts } from './progress-model.mjs';
import { currentBranch, readProgress, updateProgress } from './progress-store.mjs';

const trace = { script: 'close-abandoned-runs', input: {}, result: 'no result' };

try {
  const input = await readHookInput().catch(() => ({}));
  trace.input = input;
  const branch = currentBranch(repoRoot);
  const now = new Date().toISOString();
  // Read first: a Stop with nothing open must not create or rewrite the record.
  const hasOpen = readProgress(repoRoot, branch).entries.some((entry) => entry.status === 'started');
  const seqs = !hasOpen ? [] : updateProgress(repoRoot, branch, (progress) =>
    abandonUnclosedStarts(progress.entries, { sessionId: input.session_id, now }).map((entry) => entry.seq),
  );
  trace.result = seqs.length > 0 ? `abandoned seq ${seqs.join(',')}` : 'nothing to abandon';
} catch (error) {
  trace.result = `threw: ${error.message}`;
  console.log(JSON.stringify({ systemMessage: `close-abandoned-runs skipped: ${error.message}` }));
}
traceHook(repoRoot, trace);
