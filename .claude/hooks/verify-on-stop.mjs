// Stop hook: before Claude ends a turn, build and test whatever source changed.
//
// It avoids unnecessary builds:
//   - Only backend, frontend or hooks checks run, depending on which files changed.
//   - Docs and Markdown (except agent prompts) never trigger a build. Claude config
//     (.claude/agents, skills, rules, settings.json, CLAUDE.md) runs only the hook tests.
//   - A fingerprint of the changed files' contents is stored after a green run, so an
//     unchanged working tree is never checked twice.
//   - A clean working tree (everything committed) is not checked.
//   - It holds the build lock (.claude/.state/build.lock) while checking, so it never builds at the
//     same time as the SubagentStop hook or the review gate.
//
// On failure it blocks the turn from ending and gives Claude the error output.
// Loop guard: after MaxConsecutiveBlocks failed attempts in a row it lets the turn end
// with a warning, so a problem Claude cannot fix goes back to the user.
// The check logic lives in checks.mjs and check-runner.mjs (shared with the other hooks).
import { traceHook } from './hook-trace-store.mjs';
import { checkStaleSides, updateState } from './check-runner.mjs';
import { decideStopOutcome } from './checks.mjs';
import { readHookInput, repoRoot } from './lib.mjs';

const trace = { script: 'verify-on-stop', input: {}, result: 'no result' };

try {
  await main();
} catch (error) {
  trace.result = `threw: ${error.message}`;
  console.log(JSON.stringify({ systemMessage: `verify-on-stop skipped: ${error.message}` }));
}
traceHook(repoRoot, trace);

async function main() {
  const input = await readHookInput().catch(() => ({}));
  trace.input = input;
  const outcome = updateState(repoRoot, (state) => {
    if (!input.stop_hook_active) {
      state.consecutiveBlocks = 0;
    }
    const failures = checkStaleSides(repoRoot, state);
    const result = decideStopOutcome(failures, state.consecutiveBlocks ?? 0);
    state.consecutiveBlocks = result.consecutiveBlocks;
    return result;
  });
  trace.result = outcome.output?.decision ? 'blocked' : 'checked';
  if (outcome.output) {
    console.log(JSON.stringify(outcome.output));
  }
}
