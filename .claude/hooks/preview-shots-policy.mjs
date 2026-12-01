// Pure decision for the ux-designer's Bash guard: which command may run. No I/O, so it is unit-testable.

/** The only command the ux-designer may run: render one preview HTML file to screenshots. */
export const allowedCommandPattern =
  /^node \.claude\/tools\/preview-shots\/shoot\.mjs docs\/ux\/visual-directions\/[a-z0-9][a-z0-9-]*\.html$/;

export const allowedCommandForm =
  'node .claude/tools/preview-shots/shoot.mjs docs/ux/visual-directions/<name>.html (name: lowercase letters, digits, hyphens)';

/** True only for the exact allowed command form; anything else (or a non-string) is false. */
export function isAllowedPreviewShotsCommand(command) {
  return typeof command === 'string' && allowedCommandPattern.test(command.trim());
}
