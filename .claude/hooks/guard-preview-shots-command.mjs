// PreToolUse hook (Bash|PowerShell, ux-designer frontmatter only): the designer may run exactly one command,
// the preview screenshot tool on a file in docs/ux/visual-directions/. Exit code 2 blocks the call and shows
// the reason to Claude. Fails closed: missing or unparsable input is blocked too.
import { readHookInput } from './lib.mjs';
import { allowedCommandForm, isAllowedPreviewShotsCommand } from './preview-shots-policy.mjs';

let command;
try {
  command = (await readHookInput()).tool_input?.command;
} catch {
  command = undefined;
}

if (!isAllowedPreviewShotsCommand(command)) {
  process.stderr.write(`Blocked: the ux-designer may run only this command: ${allowedCommandForm}.\n`);
  process.exit(2);
}
