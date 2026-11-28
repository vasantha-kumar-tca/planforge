import assert from 'node:assert/strict';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { test } from 'node:test';
import { branchSlug, withBuildLock, withLock, writeJsonAtomic } from '../lib.mjs';

test('branchSlug', () => {
  const cases = [['feat/x', 'feat--x'], ['chore/credit-optimisation', 'chore--credit-optimisation'], ['a b:c', 'a_b_c'], ['', 'detached'], ['HEAD', 'HEAD']];
  for (const [branch, slug] of cases) {
    assert.equal(branchSlug(branch), slug);
  }
});

test('withLock honours timeout and stale limits; withBuildLock uses .claude/.state/build.lock', () => {
  const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'lib-lock-'));
  try {
    const file = path.join(dir, 'data');
    fs.writeFileSync(`${file}.lock`, '');
    assert.throws(() => withLock(file, () => 1, { timeoutMs: 100 }), /could not lock/);
    const old = new Date(Date.now() - 5_000);
    fs.utimesSync(`${file}.lock`, old, old);
    assert.throws(() => withLock(file, () => 1, { timeoutMs: 100, staleMs: 60_000 }), /could not lock/, 'not stale yet under a longer limit');
    assert.equal(withLock(file, () => 2, { staleMs: 1_000 }), 2);

    const seen = withBuildLock(() => fs.existsSync(path.join(dir, '.claude', '.state', 'build.lock')), dir);
    assert.equal(seen, true);
    assert.equal(fs.existsSync(path.join(dir, '.claude', '.state', 'build.lock')), false);
  } finally {
    fs.rmSync(dir, { recursive: true, force: true });
  }
});

test('writeJsonAtomic and withLock', () => {
  const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'lib-'));
  try {
    const file = path.join(dir, 'sub', 'data.json');
    writeJsonAtomic(file, { a: 1 });
    assert.deepEqual(JSON.parse(fs.readFileSync(file, 'utf8')), { a: 1 });
    assert.equal(fs.readdirSync(path.dirname(file)).length, 1, 'no temp file left');

    assert.equal(withLock(file, () => 7), 7);
    assert.equal(fs.existsSync(`${file}.lock`), false);
    assert.throws(() => withLock(file, () => { throw new Error('boom'); }), /boom/);
    assert.equal(fs.existsSync(`${file}.lock`), false, 'released after an error');

    fs.writeFileSync(`${file}.lock`, '');
    const old = new Date(Date.now() - 60_000);
    fs.utimesSync(`${file}.lock`, old, old);
    assert.equal(withLock(file, () => 'ok'), 'ok', 'stale lock is taken over');
  } finally {
    fs.rmSync(dir, { recursive: true, force: true });
  }
});

test('writeJsonAtomic retries a rename blocked by a transient lock, but not other errors', () => {
  const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'atomic-'));
  try {
    const file = path.join(dir, 'x.json');
    let failures = 2;
    const flaky = (from, to) => {
      if (failures-- > 0) {
        throw Object.assign(new Error('busy'), { code: 'EPERM' });
      }
      fs.renameSync(from, to);
    };
    writeJsonAtomic(file, { a: 1 }, { rename: flaky, sleep: () => {} });
    assert.deepEqual(JSON.parse(fs.readFileSync(file, 'utf8')), { a: 1 });
    const always = () => { throw Object.assign(new Error('busy'), { code: 'EBUSY' }); };
    assert.throws(() => writeJsonAtomic(file, {}, { rename: always, sleep: () => {} }), /busy/);
    const other = () => { throw Object.assign(new Error('nope'), { code: 'ENOENT' }); };
    assert.throws(() => writeJsonAtomic(file, {}, { rename: other, sleep: () => {} }), /nope/);
  } finally {
    fs.rmSync(dir, { recursive: true, force: true });
  }
});
