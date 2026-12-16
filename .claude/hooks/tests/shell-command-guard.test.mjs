import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import path from 'node:path';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';
import { checkCommand } from '../shell-command-guard.mjs';

const blocked = [
  'python script.py',
  'python3 -c "print(1)"',
  'py -3 x.py',
  'pip install requests',
  'pip3 list',
  'python.exe x.py',
  '/usr/bin/python3 x.py',
  'cd src && python x.py',
  'echo hi; python3 x.py',
  'cat f | python -m json.tool',
  'FOO=1 python x.py',
  'sudo python x.py',
  'timeout 10 python x.py',
  'timeout -s KILL 5 python3 x.py',
  'timeout 5m wmic cpu get name',
  'xargs python',
  'xargs -n1 python x.py',
  'ls | xargs -I {} py {}',
  'python3 - <<EOF\nprint(1)\nEOF',
  'echo $(python x.py)',
  'wmic process list',
  'WMIC.exe process where name="x" delete',
  'git log && wmic cpu get name',
  'echo "a\nb"\npython x.py',
];

const allowed = [
  'grep python file.txt',
  'grep "a; python" file.txt',
  'git log --oneline',
  'tasklist //FI "IMAGENAME eq python*"',
  'taskkill //PID 123',
  'ls ~/python-notes',
  'cat python/readme.md',
  'dotnet test --solution PlanForge.slnx',
  'node -e "console.log(1)"',
  'echo python',
  'cat <<EOF\npython x.py\nEOF',
  'npm run lint',
  'ls pythonista',
  'echo wmic',
  'timeout 10 dotnet test',
  'timeout -s KILL 5 npm run lint',
  'ls | xargs -n1 grep python',
  'xargs -I {} echo {}',
  '',
  undefined,
];

test('blocks python, py, pip and wmic at a command boundary', () => {
  for (const command of blocked) {
    assert.ok(checkCommand(command), `should block: ${command}`);
  }
});

test('names the alternative in the message', () => {
  assert.match(checkCommand('python x.py'), /dotnet test helper.*Node/);
  assert.match(checkCommand('wmic cpu'), /tasklist/);
});

test('allows commands that merely contain python or wmic', () => {
  for (const command of allowed) {
    assert.equal(checkCommand(command), null, `should allow: ${command}`);
  }
});

const hook = path.join(path.dirname(fileURLToPath(import.meta.url)), '..', 'block-hanging-commands.mjs');
const runHook = (input) => spawnSync('node', [hook], { input, encoding: 'utf8', timeout: 20_000 });

test('hook exits 2 with a reason for a blocked command', () => {
  const result = runHook(JSON.stringify({ tool_input: { command: 'python3 x.py' } }));
  assert.equal(result.status, 2);
  assert.match(result.stderr, /Blocked/);
});

test('hook exits 0 for an allowed command and for empty input', () => {
  assert.equal(runHook(JSON.stringify({ tool_input: { command: 'git log' } })).status, 0);
  assert.equal(runHook('').status, 0);
});

test('hook fails open on malformed JSON', () => {
  const result = runHook('{not json');
  assert.equal(result.status, 0);
  assert.match(result.stdout, /systemMessage/);
});
