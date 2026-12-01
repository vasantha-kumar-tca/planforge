// PreToolUse hook (Bash): blocks python/py/pip and wmic, which hang on this Windows machine.
// Exit code 2 blocks the tool call and shows the reason to Claude. Fails open on bad input.
import { readHookInput } from './lib.mjs';
import { checkCommand } from './shell-command-guard.mjs';

try {
  const input = await readHookInput();
  const reason = checkCommand(input.tool_input?.command);
  if (reason) {
    process.stderr.write(`Blocked: ${reason}\n`);
    process.exit(2);
  }
} catch (error) {
  process.stdout.write(JSON.stringify({ systemMessage: `block-hanging-commands skipped: ${error.message}` }));
}
