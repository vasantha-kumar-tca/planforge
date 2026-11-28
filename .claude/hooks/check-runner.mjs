// I/O around checks.mjs for the Stop hook and the review gate: reads the working tree, runs stale
// sides under the shared build lock, and keeps `.claude/.state/verify-state.json` up to date.
import { spawnSync } from 'node:child_process';
import fs from 'node:fs';
import path from 'node:path';
import { createCheckSets, findStaleSides, mergeRun, parseChangedFiles, runStaleSides, summariseRun } from './checks.mjs';
import { DeadlineExceededError, run, runWithDeadline, withBuildLock, writeJsonAtomic } from './lib.mjs';

const stateFile = (root) => path.join(root, '.claude', '.state', 'verify-state.json');

export function readState(root) {
  try {
    return JSON.parse(fs.readFileSync(stateFile(root), 'utf8'));
  } catch {
    return {};
  }
}

/** Locked read-modify-write of the verify state; `mutate(state)` returns the result. Builds never overlap. */
export function updateState(root, mutate, lockOptions = {}) {
  return withBuildLock(() => {
    const state = readState(root);
    const result = mutate(state);
    writeJsonAtomic(stateFile(root), state);
    return result;
  }, root, lockOptions);
}

/** Changed paths of the working tree: NUL-separated porcelain, so non-ASCII names are not quoted. */
export function changedFilesOf(root) {
  const result = spawnSync('git', ['status', '--porcelain=v1', '-uall', '-z'], { cwd: root, encoding: 'utf8', maxBuffer: 64 * 1024 * 1024 });
  return result.status === 0 ? parseChangedFiles(result.stdout) : [];
}

/** Reads a file for fingerprinting; null when it was deleted. */
export function readContent(root, file) {
  const absolute = path.join(root, file);
  return fs.existsSync(absolute) ? fs.readFileSync(absolute) : null;
}

/** Stale sides of the working tree (relevant files changed since their last green run). */
export function staleSidesOf(root, state) {
  return findStaleSides(createCheckSets(root), changedFilesOf(root), state.lastGreen, (file) => readContent(root, file));
}

/**
 * Runs the stale sides and records `lastGreen` and `lastRun` in `state`. Returns failure texts.
 * With a `deadline`, a step that runs past it is killed and DeadlineExceededError is thrown.
 * `select(stale)` narrows the sides to run (a dev agent checks only its own). `runner` is injectable for tests.
 * The record of a side is overwritten by its latest run, so a green run clears an earlier red one.
 */
export function checkStaleSides(root, state, { deadline, runner = run, select = (stale) => stale } = {}) {
  const stale = select(staleSidesOf(root, state));
  const bounded = deadline ? runWithDeadline(deadline, runner) : runner;
  const { failures, lastGreen } = runStaleSides(stale, state.lastGreen, (command, options) => bounded(command, { ...options, cwd: options?.cwd ?? root }));
  state.lastGreen = lastGreen;
  if (stale.length > 0) {
    state.lastRun = mergeRun(state.lastRun, summariseRun(stale, failures, new Date().toISOString()));
  }
  return failures;
}

/** Why the review gate denies when its check run threw. */
export function gateErrorReason(error) {
  return error instanceof DeadlineExceededError ? 'checks did not finish in time; re-run' : `gate error: ${error.message}`;
}
