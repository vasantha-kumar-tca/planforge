// PreToolUse hook (Bash): makes Claude Code prompt before a force-delete of a local branch or a remote
// branch deletion, even when a broader allow rule such as `git branch -d:*` matches. Fails open on bad input.
import { checkGitDeletion } from './git-deletion-policy.mjs';
import { readHookInput } from './lib.mjs';

try {
  const input = await readHookInput();
  const reason = checkGitDeletion(input.tool_input?.command);
  if (reason) {
    process.stdout.write(
      JSON.stringify({
        hookSpecificOutput: {
          hookEventName: 'PreToolUse',
          permissionDecision: 'ask',
          permissionDecisionReason: reason,
        },
      }),
    );
  }
} catch (error) {
  process.stdout.write(JSON.stringify({ systemMessage: `guard-git-deletions skipped: ${error.message}` }));
}
