import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import path from 'node:path';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';
import { checkGitDeletion, forceDeleteReason, remoteDeleteReason } from '../git-deletion-policy.mjs';

const forceDeletes = [
  'git branch -D feat/x',
  'git branch -d -f x',
  'git branch -d x -f',
  'git branch -d --force x',
  'git branch --force -d x',
  'git branch --delete --force x',
  'git branch --force --delete x',
  'git branch -df x',
  'git branch -fd x',
  'git branch -D x y',
  'git branch x -D',
  'git branch --del --forc x',
  'git branch -d "-f" x',
  'git -C repo branch -D x',
  'git -c core.x=1 branch -d -f x',
  'git.exe branch -D x',
  'cd repo && git branch -D x',
  'git switch main; git branch -d -f x',
  'git log | git branch -D x',
  'git merge --ff-only x && git branch -D x',
  'GIT_TRACE=1 git branch -D x',
  'echo $(git branch -D x)',
];

const remoteDeletes = [
  'git push origin --delete feat/x',
  'git push --delete origin feat/x',
  'git push origin -d feat/x',
  'git push -ud origin feat/x',
  'git push -du origin feat/x',
  'git push origin :feat/x',
  'git push origin +:feat/x',
  'git push origin ":feat/x"',
  'git push origin --del feat/x',
  'git switch main && git push origin :feat/x',
];

const untouched = [
  'git branch',
  'git branch -d feat/x',
  'git branch -d feat/x other',
  'git branch --delete feat/x',
  'git branch --show-current',
  'git branch --list "feat/*"',
  'git branch -a',
  'git branch -vv',
  'git branch --merged main',
  'git branch -f x main',
  'git branch --force x main',
  'git branch -m old new',
  'git branch -M old new',
  'git branch --set-upstream-to=origin/x',
  'git switch -c x',
  'git switch -d x',
  'git merge --ff-only feat/x && git branch -d feat/x',
  'git push origin feat/x',
  'git push',
  'git push -u origin feat/x',
  'git push -uf origin feat/x',
  'git status',
  'echo git branch -D x',
  'grep "git branch -D" notes.md',
  'cat <<EOF\ngit branch -D x\nEOF',
  'ls -d x -f',
  '',
  undefined,
];

test('asks before a force-delete of a local branch in every flag order', () => {
  for (const command of forceDeletes) {
    assert.equal(checkGitDeletion(command), forceDeleteReason, `should ask: ${command}`);
  }
});

test('asks before deleting a remote branch', () => {
  for (const command of remoteDeletes) {
    assert.equal(checkGitDeletion(command), remoteDeleteReason, `should ask: ${command}`);
  }
});

test('leaves safe git commands and lookalikes untouched', () => {
  for (const command of untouched) {
    assert.equal(checkGitDeletion(command), null, `should not ask: ${command}`);
  }
});

const hook = path.join(path.dirname(fileURLToPath(import.meta.url)), '..', 'guard-git-deletions.mjs');
const runHook = (input) => spawnSync('node', [hook], { input, encoding: 'utf8', timeout: 20_000 });

test('hook answers ask with the reason for a force-delete', () => {
  const result = runHook(JSON.stringify({ tool_input: { command: 'git branch -d x -f' } }));
  assert.equal(result.status, 0);
  const output = JSON.parse(result.stdout).hookSpecificOutput;
  assert.equal(output.hookEventName, 'PreToolUse');
  assert.equal(output.permissionDecision, 'ask');
  assert.equal(output.permissionDecisionReason, forceDeleteReason);
});

test('hook is silent for a plain delete and for empty input', () => {
  const plain = runHook(JSON.stringify({ tool_input: { command: 'git branch -d feat/x' } }));
  assert.equal(plain.status, 0);
  assert.equal(plain.stdout, '');
  assert.equal(runHook('').stdout, '');
});

test('hook fails open on malformed JSON', () => {
  const result = runHook('{not json');
  assert.equal(result.status, 0);
  assert.match(result.stdout, /systemMessage/);
});
