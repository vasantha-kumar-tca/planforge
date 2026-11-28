// Stop hook against a temp git repository: checks changed sides, blocks on red, and shares the build lock.
import assert from 'node:assert/strict';
import { execFileSync, spawn, spawnSync } from 'node:child_process';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { after, before, test } from 'node:test';
import { fileURLToPath } from 'node:url';

const hooksDir = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
let repo;

const git = (...args) => execFileSync('git', args, { cwd: repo, encoding: 'utf8' });
const write = (file, text) => {
  fs.mkdirSync(path.dirname(path.join(repo, file)), { recursive: true });
  fs.writeFileSync(path.join(repo, file), text);
};
const env = () => {
  const vars = { ...process.env, CLAUDE_PROJECT_DIR: repo };
  delete vars.NODE_TEST_CONTEXT;
  return vars;
};
const state = () => JSON.parse(fs.readFileSync(path.join(repo, '.claude', '.state', 'verify-state.json'), 'utf8'));
const okTest = "import { test } from 'node:test';\ntest('ok', () => {});\n";
const badTest = "import { test } from 'node:test';\ntest('bad', () => { throw new Error('boom'); });\n";

function runHook(input = {}) {
  const result = spawnSync(process.execPath, [path.join(hooksDir, 'verify-on-stop.mjs')], { input: JSON.stringify(input), encoding: 'utf8', env: env(), cwd: repo });
  return { code: result.status, out: result.stdout.trim() ? JSON.parse(result.stdout) : null };
}

before(() => {
  repo = fs.mkdtempSync(path.join(os.tmpdir(), 'on-stop-'));
  git('init', '-q', '-b', 'feat/x');
  git('config', 'user.email', 't@t');
  git('config', 'user.name', 't');
  write('a.txt', 'a');
  write('.gitignore', '.claude/progress/\n.claude/.state/\n');
  git('add', '-A');
  git('commit', '-qm', 'init');
});
after(() => fs.rmSync(repo, { recursive: true, force: true }));

test('a clean tree and docs-only changes run nothing', () => {
  assert.deepEqual(runHook(), { code: 0, out: null });
  write('docs/x.md', 'text');
  assert.deepEqual(runHook(), { code: 0, out: null });
  assert.equal(fs.existsSync(path.join(repo, '.claude', '.state', 'verify-state.json')), true);
  assert.equal(state().lastRun, undefined);
});

test('changed hooks are checked once; red blocks with a loop guard; the record keeps lastRun', () => {
  write('.claude/hooks/tests/t.test.mjs', okTest);
  assert.deepEqual(runHook(), { code: 0, out: null });
  assert.deepEqual(state().lastRun.sides, { hooks: 'green' });
  const green = state().lastGreen.hooks;

  write('.claude/hooks/tests/t.test.mjs', badTest);
  const first = runHook();
  assert.equal(first.out.decision, 'block');
  assert.match(first.out.reason, /hook tests/);
  assert.deepEqual(state().lastRun.sides, { hooks: 'red' });
  assert.equal(state().lastGreen.hooks, green);
  assert.equal(runHook({ stop_hook_active: true }).out.decision, 'block');
  assert.equal(runHook({ stop_hook_active: true }).out.decision, 'block');
  assert.match(runHook({ stop_hook_active: true }).out.systemMessage, /still failing/);
  assert.equal(fs.existsSync(path.join(repo, '.claude', '.state', 'build.lock')), false, 'lock released');
});

test('waits for the build lock, so it never builds at the same time as another hook', async () => {
  write('.claude/hooks/tests/t.test.mjs', `${okTest}// changed, so the side is stale again\n`);
  const lock = path.join(repo, '.claude', '.state', 'build.lock');
  fs.mkdirSync(path.dirname(lock), { recursive: true });
  fs.writeFileSync(lock, '');
  const startedAt = Date.now();
  const child = spawn(process.execPath, [path.join(hooksDir, 'verify-on-stop.mjs')], { env: env(), cwd: repo });
  let stdout = '';
  child.stdout.on('data', (chunk) => (stdout += chunk));
  child.stdin.end('{}');
  const finished = new Promise((resolve) => child.on('close', resolve));

  await new Promise((resolve) => setTimeout(resolve, 700));
  assert.equal(child.exitCode, null, 'still waiting while the lock is held');
  assert.equal(state().lastRun.sides.hooks, 'red', 'nothing ran under the held lock');
  fs.rmSync(lock);

  assert.equal(await finished, 0);
  assert.ok(Date.now() - startedAt >= 700);
  assert.equal(stdout.trim(), '');
  assert.equal(state().lastRun.sides.hooks, 'green');
  assert.equal(fs.existsSync(lock), false);
});

test('bad stdin does not crash the hook', () => {
  const result = spawnSync(process.execPath, [path.join(hooksDir, 'verify-on-stop.mjs')], { input: '{not json', encoding: 'utf8', env: env(), cwd: repo });
  assert.equal(result.status, 0);
});
