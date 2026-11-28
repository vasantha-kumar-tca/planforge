import assert from 'node:assert/strict';
import path from 'node:path';
import { test } from 'node:test';
import { repoRoot, run, toRepoPath } from '../lib.mjs';

test('toRepoPath returns forward-slash repo paths and null outside the repo or when empty', () => {
  assert.equal(toRepoPath(path.join(repoRoot, 'src', 'a.cs')), 'src/a.cs');
  assert.equal(toRepoPath('src/a.cs'), 'src/a.cs');
  assert.equal(toRepoPath(path.join(repoRoot, '..', 'outside.txt')), null);
  assert.equal(toRepoPath(''), null);
  assert.equal(toRepoPath(undefined), null);
});

test('run reports success, failure and combined output', () => {
  const ok = run('node -e "console.log(1)"');
  assert.equal(ok.ok, true);
  assert.match(ok.output, /1/);
  const bad = run('node -e "console.error(2);process.exit(3)"');
  assert.equal(bad.ok, false);
  assert.match(bad.output, /2/);
});
