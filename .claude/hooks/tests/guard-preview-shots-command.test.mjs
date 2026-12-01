import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import path from 'node:path';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';
import { isAllowedPreviewShotsCommand } from '../preview-shots-policy.mjs';

const hook = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..', 'guard-preview-shots-command.mjs');
const allowed = 'node .claude/tools/preview-shots/shoot.mjs docs/ux/visual-directions/redesign-a-atlas.html';

function runHook(stdin) {
  return spawnSync(process.execPath, [hook], { input: stdin, encoding: 'utf8', timeout: 15_000 });
}

const bashInput = (command) => JSON.stringify({ tool_name: 'Bash', tool_input: { command } });

test('the exact preview command is allowed, with surrounding whitespace trimmed', () => {
  assert.equal(runHook(bashInput(allowed)).status, 0);
  assert.equal(runHook(bashInput(`  ${allowed}\n`)).status, 0);
});

const blocked = {
  'npm ci': 'npm ci --prefix .claude/tools/preview-shots',
  'npm --version': 'npm --version',
  'node -e': 'node -e "console.log(1)"',
  'another script': 'node .claude/hooks/format-file.mjs',
  'another script in the tool folder': 'node .claude/tools/preview-shots/plan.mjs docs/ux/visual-directions/a.html',
  'parent path': 'node .claude/tools/preview-shots/shoot.mjs docs/ux/visual-directions/../../../README.html',
  'path outside visual-directions': 'node .claude/tools/preview-shots/shoot.mjs docs/ux/design-system.html',
  'subfolder': 'node .claude/tools/preview-shots/shoot.mjs docs/ux/visual-directions/sub/a.html',
  'uppercase name': 'node .claude/tools/preview-shots/shoot.mjs docs/ux/visual-directions/Atlas.html',
  'not html': 'node .claude/tools/preview-shots/shoot.mjs docs/ux/visual-directions/atlas.md',
  'leading hyphen': 'node .claude/tools/preview-shots/shoot.mjs docs/ux/visual-directions/-a.html',
  'semicolon': `${allowed}; rm -rf x`,
  'and': `${allowed} && npm --version`,
  'pipe': `${allowed} | cat`,
  'redirect': `${allowed} > out.txt`,
  'command substitution': `${allowed} $(whoami)`,
  'backticks': `${allowed} \`whoami\``,
  'newline': `${allowed}\nnpm --version`,
  'extra argument': `${allowed} --flag`,
  'second file': `${allowed} docs/ux/visual-directions/b.html`,
  'prefix command': `echo hi; ${allowed}`,
};

for (const [name, command] of Object.entries(blocked)) {
  test(`blocks: ${name}`, () => {
    const result = runHook(bashInput(command));
    assert.equal(result.status, 2);
    assert.match(result.stderr, /shoot\.mjs docs\/ux\/visual-directions/);
  });
}

test('fails closed on empty, malformed or incomplete input', () => {
  for (const stdin of ['', '   ', 'not json', '{', '{}', JSON.stringify({ tool_input: {} }), JSON.stringify({ tool_input: { command: 5 } })]) {
    assert.equal(runHook(stdin).status, 2, JSON.stringify(stdin));
  }
});

test('the pure policy rejects non-strings', () => {
  for (const value of [undefined, null, 5, {}, []]) assert.equal(isAllowedPreviewShotsCommand(value), false);
});
