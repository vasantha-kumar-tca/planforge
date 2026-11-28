// I/O for the progress record: git snapshots and the per-branch JSON file plus its Markdown sheet.
// Decisions and rendering live in progress-model.mjs.
import { execFileSync } from 'node:child_process';
import fs from 'node:fs';
import path from 'node:path';
import { branchSlug, withLock, writeJsonAtomic } from './lib.mjs';
import { MaxChangedFiles, SchemaVersion, derivePhase, emptyProgress, migrateProgress, renderSheet } from './progress-model.mjs';
import { parseChangedFiles } from './checks.mjs';

const ignoredPrefixes = ['.claude/progress/', '.claude/.state/'];

function git(root, args) {
  return execFileSync('git', args, { cwd: root, encoding: 'utf8', stdio: ['ignore', 'pipe', 'ignore'], maxBuffer: 64 * 1024 * 1024 });
}

export function currentBranch(root) {
  try {
    return git(root, ['rev-parse', '--abbrev-ref', 'HEAD']).trim() || 'detached';
  } catch {
    return 'detached';
  }
}

/** Dirty working-tree paths mapped to `git hash-object` blob SHAs (nothing is written to git). */
export function snapshotTree(root) {
  const paths = parseChangedFiles(git(root, ['status', '--porcelain=v1', '-uall', '-z'])).filter(
    (file) => !ignoredPrefixes.some((prefix) => file.startsWith(prefix)),
  );
  const snapshot = {};
  for (const file of paths) {
    snapshot[file] = hashOf(root, file);
  }
  return snapshot;
}

function hashOf(root, file) {
  const absolute = path.join(root, file);
  if (!fs.existsSync(absolute) || !fs.statSync(absolute).isFile()) {
    return 'deleted';
  }
  try {
    return git(root, ['hash-object', '--', file]).trim();
  } catch {
    return 'unreadable';
  }
}

/** Paths dirty now that are new or re-hashed since `startSnapshot`; pre-dirty unchanged files are excluded. */
export function changedSince(root, startSnapshot = {}) {
  const now = snapshotTree(root);
  return Object.keys(now).filter((file) => startSnapshot[file] !== now[file]);
}

/** `{ changed, top }` for a list of changed paths, with "(+a/-d)" counts from git numstat. */
export function describeFiles(root, files) {
  const stats = new Map();
  try {
    for (const line of git(root, ['diff', '--numstat', 'HEAD']).split(/\r?\n/)) {
      const [added, deleted, file] = line.split('\t');
      if (file) {
        stats.set(file, `(+${added}/-${deleted})`);
      }
    }
  } catch {
    // No HEAD or git failure: show paths only.
  }
  return { changed: files.length, top: files.slice(0, MaxChangedFiles).map((file) => `${file} ${stats.get(file) ?? '(new)'}`) };
}

function progressFile(root, branch) {
  return path.join(root, '.claude', 'progress', `${branchSlug(branch)}.json`);
}

export function readProgress(root, branch) {
  try {
    return JSON.parse(fs.readFileSync(progressFile(root, branch), 'utf8'));
  } catch {
    return emptyProgress(branch);
  }
}

/** Migrates an existing record below the current schema (locked, once). A missing file is left alone. */
export function ensureCurrentSchema(root, branch) {
  if (fs.existsSync(progressFile(root, branch)) && readProgress(root, branch).schemaVersion !== SchemaVersion) {
    updateProgress(root, branch, () => null);
  }
}

/** Locked read-modify-write. `mutate(progress)` edits it in place; the sheet is re-rendered. Returns the result of `mutate`. */
export function updateProgress(root, branch, mutate, { checks = {} } = {}) {
  const file = progressFile(root, branch);
  return withLock(file, () => {
    const progress = readProgress(root, branch);
    migrateProgress(progress, new Date().toISOString());
    const result = mutate(progress);
    writeJsonAtomic(file, progress);
    const phase = derivePhase(progress.entries, checks);
    fs.writeFileSync(file.replace(/\.json$/, '.md'), renderSheet({ ...progress, phase }));
    return result;
  });
}

export function nextSeq(progress) {
  return progress.entries.reduce((max, entry) => Math.max(max, entry.seq), 0) + 1;
}

/** Per-side check state from the Stop hook's `lastRun` record. */
export function readChecks(root) {
  try {
    const state = JSON.parse(fs.readFileSync(path.join(root, '.claude', '.state', 'verify-state.json'), 'utf8'));
    return state.lastRun?.sides ?? {};
  } catch {
    return {};
  }
}
