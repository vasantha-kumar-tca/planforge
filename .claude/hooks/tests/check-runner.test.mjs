// M1: the review gate's shared deadline, process-tree kill and lock release (injected clock and runner).
import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { after, before, test } from 'node:test';
import { checkStaleSides, gateErrorReason, updateState } from '../check-runner.mjs';
import {
  createDeadline,
  DeadlineExceededError,
  GateDeadlineMs,
  HookTimeoutMs,
  killProcessTree,
  run,
  runWithDeadline,
  withLock,
} from '../lib.mjs';

const clock = (start = 0) => {
  let time = start;
  return { now: () => time, advance: (ms) => (time += ms) };
};

test('the gate deadline is one named constant, safely below the hook timeout', () => {
  assert.ok(GateDeadlineMs <= HookTimeoutMs - 30_000);
  assert.ok(GateDeadlineMs > 0);
});

test('createDeadline counts down on the injected clock', () => {
  const time = clock(1_000);
  const deadline = createDeadline(500, time.now);
  assert.equal(deadline.remainingMs(), 500);
  time.advance(600);
  assert.equal(deadline.remainingMs(), -100);
});

test('runWithDeadline caps each step at the time left and throws when none is left', () => {
  const time = clock();
  const deadline = createDeadline(1_000, time.now);
  const seen = [];
  const bounded = runWithDeadline(deadline, (command, options) => {
    seen.push(options.timeoutMs);
    time.advance(400);
    return { ok: true, output: '', timedOut: false };
  });
  bounded('a', { timeoutMs: 5_000 });
  bounded('b', {});
  assert.deepEqual(seen, [1_000, 600]);
  time.advance(10_000);
  assert.throws(() => bounded('c', {}), DeadlineExceededError);
});

test('runWithDeadline throws when a step was cut off by the deadline, not by its own limit', () => {
  const time = clock();
  const deadline = createDeadline(1_000, time.now);
  const cutOff = runWithDeadline(deadline, () => {
    time.advance(1_000);
    return { ok: false, output: 'killed', timedOut: true };
  });
  assert.throws(() => cutOff('a'), DeadlineExceededError);
  const own = runWithDeadline(createDeadline(10_000, time.now), () => ({ ok: false, output: 'slow', timedOut: true }));
  assert.equal(own('a').timedOut, true, 'a step that hit its own limit is a plain failure');
});

test('withLock gives up with DeadlineExceededError while waiting and leaves the other holder alone', () => {
  const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'deadline-lock-'));
  try {
    const file = path.join(dir, 'x');
    fs.writeFileSync(`${file}.lock`, String(process.pid));
    const time = clock();
    const deadline = createDeadline(100, time.now);
    assert.throws(
      () => withLock(file, () => 1, { deadline, now: time.now, sleep: time.advance, timeoutMs: 60_000 }),
      DeadlineExceededError,
    );
    assert.ok(fs.existsSync(`${file}.lock`), 'the live holder keeps its lock');
  } finally {
    fs.rmSync(dir, { recursive: true, force: true });
  }
});

test('withLock releases the lock when the action throws and removes its signal handlers', () => {
  const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'signal-lock-'));
  try {
    const file = path.join(dir, 'x');
    const before = [process.listenerCount('SIGINT'), process.listenerCount('SIGTERM'), process.listenerCount('exit')];
    withLock(file, () => {
      assert.equal(process.listenerCount('SIGINT'), before[0] + 1);
      assert.equal(process.listenerCount('SIGTERM'), before[1] + 1);
    });
    assert.throws(() => withLock(file, () => { throw new DeadlineExceededError('x'); }), DeadlineExceededError);
    assert.ok(!fs.existsSync(`${file}.lock`));
    assert.deepEqual([process.listenerCount('SIGINT'), process.listenerCount('SIGTERM'), process.listenerCount('exit')], before);
  } finally {
    fs.rmSync(dir, { recursive: true, force: true });
  }
});

test('killProcessTree uses taskkill /T on Windows and the process group elsewhere', () => {
  const calls = [];
  killProcessTree(42, { platform: 'win32', spawn: (...args) => calls.push(args) });
  assert.deepEqual(calls[0].slice(0, 2), ['taskkill', ['/PID', '42', '/T', '/F']]);
  const kills = [];
  killProcessTree(42, { platform: 'linux', kill: (...args) => kills.push(args) });
  assert.deepEqual(kills, [[-42, 'SIGKILL']]);
  killProcessTree(42, { platform: 'linux', kill: () => { throw new Error('ESRCH'); } });
});

test('run kills a step that outlives its timeout, children included, and reports timedOut', () => {
  const started = Date.now();
  const result = run(`"${process.execPath}" -e "setTimeout(() => {}, 60000)"`, { timeoutMs: 700 });
  assert.equal(result.timedOut, true);
  assert.equal(result.ok, false);
  assert.ok(Date.now() - started < 20_000);
  const ok = run(`"${process.execPath}" -e "console.log('hi')"`, { timeoutMs: 20_000 });
  assert.deepEqual([ok.ok, ok.timedOut, ok.output.trim()], [true, false, 'hi']);
});

test('gateErrorReason names the deadline, other errors keep their message', () => {
  assert.equal(gateErrorReason(new DeadlineExceededError('x')), 'checks did not finish in time; re-run');
  assert.equal(gateErrorReason(new Error('boom')), 'gate error: boom');
});

// ---- against a temp git repository ----

let repo;
before(() => {
  repo = fs.mkdtempSync(path.join(os.tmpdir(), 'check-runner-'));
  execFileSync('git', ['init', '-q', '-b', 'main'], { cwd: repo });
  fs.mkdirSync(path.join(repo, '.claude', 'hooks'), { recursive: true });
  fs.writeFileSync(path.join(repo, '.claude', 'hooks', 'x.mjs'), 'export {};\n');
});
after(() => fs.rmSync(repo, { recursive: true, force: true }));

test('checkStaleSides: an exhausted deadline throws, and the lock is released', () => {
  const time = clock();
  const deadline = createDeadline(100, time.now);
  time.advance(200);
  assert.throws(() => updateState(repo, (state) => checkStaleSides(repo, state, { deadline }), { deadline }), DeadlineExceededError);
  assert.ok(!fs.existsSync(path.join(repo, '.claude', '.state', 'build.lock')));
});

test('checkStaleSides: a step that eats the deadline aborts the run and leaves the side unrecorded', () => {
  const time = clock();
  const deadline = createDeadline(1_000, time.now);
  const state = {};
  const runner = () => {
    time.advance(2_000);
    return { ok: false, output: 'killed', timedOut: true };
  };
  assert.throws(() => checkStaleSides(repo, state, { deadline, runner }), DeadlineExceededError);
  assert.equal(state.lastGreen, undefined);
  assert.equal(state.lastRun, undefined);
});

test('checkStaleSides: a green run records the side; a later green run overwrites an earlier red (N7)', () => {
  const state = { lastRun: { at: 'old', sides: { hooks: 'red' } } };
  assert.deepEqual(checkStaleSides(repo, state, { runner: () => ({ ok: true, output: '', timedOut: false }) }), []);
  assert.equal(state.lastRun.sides.hooks, 'green');
  assert.ok(state.lastGreen.hooks);
});
