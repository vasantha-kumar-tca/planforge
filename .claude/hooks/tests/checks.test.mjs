import assert from 'node:assert/strict';
import path from 'node:path';
import { test } from 'node:test';
import {
  MaxConsecutiveBlocks,
  MaxReportedLines,
  createCheckSets,
  decideStopOutcome,
  findStaleSides,
  fingerprintOf,
  mergeRun,
  parseChangedFiles,
  runStaleSides,
  runSteps,
  summarise,
  summariseRun,
} from '../checks.mjs';

const root = path.resolve('repo');
const [backend, frontend, hooks] = createCheckSets(root);

test('side detection', () => {
  const cases = [
    [backend, 'src/App/ReqMapper.Api/Program.cs', true],
    [backend, 'ReqMapper.slnx', true],
    [backend, 'global.json', true],
    [backend, 'src/Agents/ReqMapper.Agents/Prompts/planner.md', true],
    [backend, 'docs/architecture.md', false],
    [backend, '.claude/settings.json', false],
    [backend, 'src/web/src/app/app.ts', false],
    [frontend, 'src/web/src/app/app.ts', true],
    [frontend, 'src/web/package.json', true],
    [frontend, 'src/web/dist/main.js', false],
    [frontend, 'src/web/node_modules/x/index.js', false],
    [frontend, 'src/web/README.md', false],
    [frontend, 'src/App/ReqMapper.Api/Program.cs', false],
    [hooks, '.claude/hooks/checks.mjs', true],
    [hooks, '.claude/hooks/tests/checks.test.mjs', true],
    [hooks, '.claude/settings.json', true],
    [hooks, '.claude/agents/devex-engineer.md', true],
    [hooks, '.claude/skills/build-hook/SKILL.md', true],
    [hooks, '.claude/rules/git.md', true],
    [hooks, 'CLAUDE.md', true],
    [hooks, '.claude/progress/run.json', false],
    [hooks, 'docs/architecture.md', false],
    [hooks, 'src/web/CLAUDE.md', false],
    [hooks, 'src/web/src/app/app.ts', false],
    [backend, '.claude/hooks/checks.mjs', false],
    [frontend, '.claude/hooks/checks.mjs', false],
  ];
  for (const [set, file, expected] of cases) {
    assert.equal(set.isRelevant(file), expected, `${set.name} ${file}`);
  }
});

test('steps use paths under the given root', () => {
  assert.equal(backend.steps[0].cwd, root);
  assert.equal(frontend.steps[0].cwd, path.join(root, 'src', 'web'));
});

test('hooks side runs the test glob from the repo root', () => {
  assert.equal(hooks.steps.length, 1);
  assert.equal(hooks.steps[0].command, 'node --test ".claude/hooks/tests/*.test.mjs"');
  assert.equal(hooks.steps[0].cwd, root);
});

test('a hooks-only change makes only the hooks side stale', () => {
  const read = () => 'content';
  const stale = findStaleSides(createCheckSets(root), ['.claude/hooks/checks.mjs'], {}, read);
  assert.deepEqual(stale.map((s) => s.checkSet.name), ['hooks']);

  const green = { hooks: stale[0].fingerprint };
  assert.deepEqual(findStaleSides(createCheckSets(root), ['.claude/hooks/checks.mjs'], green, read), []);
});

test('parseChangedFiles reads NUL-separated porcelain: renames, spaces, non-ASCII, empty input', () => {
  const porcelain = [' M src/a.cs', '?? src/b c.cs', 'R  src/new.cs', 'old.cs', '?? docs/caf\u00e9/\u65e5\u672c.md', ''].join('\0');
  assert.deepEqual(parseChangedFiles(porcelain), ['src/a.cs', 'src/b c.cs', 'src/new.cs', 'docs/café/日本.md']);
  assert.deepEqual(parseChangedFiles(''), []);
  assert.deepEqual(parseChangedFiles(undefined), []);
});

test('fingerprint is order independent and content sensitive', () => {
  const read = (contents) => (file) => contents[file] ?? null;
  const a = fingerprintOf(['x', 'y'], read({ x: '1', y: '2' }));
  assert.equal(a, fingerprintOf(['y', 'x'], read({ x: '1', y: '2' })));
  assert.notEqual(a, fingerprintOf(['x', 'y'], read({ x: '1', y: '3' })));
  assert.notEqual(a, fingerprintOf(['x', 'y'], read({ x: '1' })));
});

test('findStaleSides skips untouched, clean and green sides', () => {
  const read = () => 'content';
  const sets = createCheckSets(root);
  assert.deepEqual(findStaleSides(sets, ['docs/a.md'], {}, read), []);
  assert.deepEqual(findStaleSides(sets, [], {}, read), []);

  const stale = findStaleSides(sets, ['src/a.cs', 'src/web/a.ts'], {}, read);
  assert.deepEqual(stale.map((s) => s.checkSet.name), ['backend', 'frontend']);

  const lastGreen = { backend: stale[0].fingerprint };
  const stillStale = findStaleSides(sets, ['src/a.cs', 'src/web/a.ts'], lastGreen, read);
  assert.deepEqual(stillStale.map((s) => s.checkSet.name), ['frontend']);

  assert.equal(findStaleSides(sets, ['src/a.cs'], undefined, read).length, 1);
});

test('summarise keeps important lines and caps the count', () => {
  assert.equal(summarise('ok\nerror CS1\nfine'), 'error CS1');
  assert.equal(summarise('a\n\nb'), 'a\nb');
  assert.equal(summarise(undefined), '');
  const many = Array.from({ length: 200 }, (_, i) => `error ${i}`).join('\n');
  const lines = summarise(many).split('\n');
  assert.equal(lines.length, MaxReportedLines);
  assert.equal(lines.at(-1), 'error 199');
});

test('runSteps stops at the first failing step', () => {
  const calls = [];
  const fake = (command) => {
    calls.push(command);
    return { ok: command !== 'two', output: 'error boom' };
  };
  const steps = [1, 2, 3].map((n) => ({ label: `s${n}`, command: ['one', 'two', 'three'][n - 1], cwd: root }));
  const failure = runSteps(steps, fake);
  assert.deepEqual(calls, ['one', 'two']);
  assert.match(failure, /check failed at "s2" \(two\):\nerror boom/);
  assert.equal(runSteps([], fake), null);
});

test('runStaleSides records green sides and collects failures', () => {
  const stale = [
    { checkSet: { name: 'backend', steps: [{ label: 'b', command: 'good', cwd: root }] }, fingerprint: 'fb' },
    { checkSet: { name: 'frontend', steps: [{ label: 'f', command: 'bad', cwd: root }] }, fingerprint: 'ff' },
  ];
  const fake = (command) => ({ ok: command === 'good', output: 'failed' });
  const { failures, lastGreen } = runStaleSides(stale, { old: 'x' }, fake);
  assert.deepEqual(lastGreen, { old: 'x', backend: 'fb' });
  assert.equal(failures.length, 1);
  assert.match(failures[0], /^frontend check failed/);
});

test('decideStopOutcome maps failures to hook output', () => {
  assert.deepEqual(decideStopOutcome([], 2), { output: null, consecutiveBlocks: 0 });

  const blocked = decideStopOutcome(['f1', 'f2'], 0);
  assert.equal(blocked.output.decision, 'block');
  assert.match(blocked.output.reason, /f1\n\nf2/);
  assert.equal(blocked.consecutiveBlocks, 1);

  assert.equal(decideStopOutcome(['f'], MaxConsecutiveBlocks - 1).output.decision, 'block');

  const released = decideStopOutcome(['f'], MaxConsecutiveBlocks);
  assert.equal(released.output.decision, undefined);
  assert.match(released.output.systemMessage, /still failing after 3 attempts/);
  assert.equal(released.consecutiveBlocks, 0);
});

test('mergeRun lets the latest run of a side overwrite it and keeps the other sides (N7)', () => {
  const previous = { at: 'a', sides: { hooks: 'red', backend: 'red' } };
  assert.deepEqual(mergeRun(previous, { at: 'b', sides: { hooks: 'green' } }), { at: 'b', sides: { hooks: 'green', backend: 'red' } });
  assert.deepEqual(mergeRun(undefined, { at: 'b', sides: { hooks: 'red' } }), { at: 'b', sides: { hooks: 'red' } });
});

test('summariseRun marks each stale side green or red', () => {
  const stale = [{ checkSet: { name: 'backend' } }, { checkSet: { name: 'hooks' } }];
  const run = summariseRun(stale, ['hooks check failed at "x"'], 'T');
  assert.deepEqual(run, { at: 'T', sides: { backend: 'green', hooks: 'red' } });
});
