// Shared helpers for ReqMapper's Claude Code hooks.
import { spawnSync } from 'node:child_process';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

/** Absolute path of the repository root. */
export const repoRoot =
  process.env.CLAUDE_PROJECT_DIR ?? path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..', '..');

/** Reads the hook's JSON input from stdin. */
export async function readHookInput() {
  let raw = '';
  for await (const chunk of process.stdin) {
    raw += chunk;
  }
  return raw.trim() ? JSON.parse(raw) : {};
}

/** Repository-relative path with forward slashes, or null when the path is outside the repo. */
export function toRepoPath(filePath) {
  if (!filePath) {
    return null;
  }
  const relative = path.relative(repoRoot, path.resolve(repoRoot, filePath)).split(path.sep).join('/');
  return relative.startsWith('..') ? null : relative;
}

/** Longest run of one check step. */
export const StepTimeoutMs = 600_000;
const StepRunnerGraceMs = 15_000;

/**
 * Runs a shell command and returns { ok, output, timedOut } with stdout and stderr combined.
 * A shell is used so that npm/npx resolve to their .cmd shims on Windows. The command runs inside
 * step-runner.mjs, which kills the whole process tree on timeout; the outer timeout is only a backstop.
 */
export function run(command, { cwd = repoRoot, timeoutMs = StepTimeoutMs } = {}) {
  const stepRunner = path.join(path.dirname(fileURLToPath(import.meta.url)), 'step-runner.mjs');
  const result = spawnSync(process.execPath, [stepRunner, String(timeoutMs), command], {
    cwd,
    encoding: 'utf8',
    timeout: timeoutMs + StepRunnerGraceMs,
    killSignal: 'SIGKILL',
    maxBuffer: 64 * 1024 * 1024,
    env: { ...process.env, DOTNET_NOLOGO: '1', NO_COLOR: '1', FORCE_COLOR: '0' },
  });
  try {
    const { status, output, timedOut } = JSON.parse(result.stdout);
    return { ok: status === 0, output, timedOut };
  } catch {
    const output = `${result.stdout ?? ''}${result.stderr ?? ''}`;
    const reason = result.error?.message ?? 'step runner failed';
    return { ok: false, output: `${output}\n${reason}`, timedOut: result.error?.code === 'ETIMEDOUT' };
  }
}

/** Kills `pid` and its descendants: `taskkill /T` on Windows, the process group elsewhere. Best effort. */
export function killProcessTree(pid, { platform = process.platform, spawn = spawnSync, kill = process.kill } = {}) {
  if (platform === 'win32') {
    spawn('taskkill', ['/PID', String(pid), '/T', '/F'], { stdio: 'ignore' });
    return;
  }
  try {
    kill(-pid, 'SIGKILL');
  } catch {
    // Already gone.
  }
}

/** File-system-safe name for a git branch: `feat/x` -> `feat--x`. */
export function branchSlug(branch) {
  const slug = String(branch ?? '')
    .replace(/\//g, '--')
    .replace(/[^A-Za-z0-9._-]/g, '_')
    .replace(/^\.+/, '_');
  return slug || 'detached';
}

const RenameAttempts = 10;
const RenameRetryMs = 50;

/**
 * Writes JSON to a temp file in the same folder, then renames it over the target.
 * On Windows a rename over a file that a scanner or reader briefly holds fails with EPERM/EBUSY/EACCES,
 * so it is retried a few times. `rename` and `sleep` are injectable for tests.
 */
export function writeJsonAtomic(file, value, { rename = fs.renameSync, sleep = sleepSync } = {}) {
  fs.mkdirSync(path.dirname(file), { recursive: true });
  const temp = `${file}.${process.pid}.tmp`;
  fs.writeFileSync(temp, JSON.stringify(value, null, 2));
  for (let attempt = 1; ; attempt++) {
    try {
      rename(temp, file);
      return;
    } catch (error) {
      if (!['EPERM', 'EBUSY', 'EACCES'].includes(error.code) || attempt >= RenameAttempts) {
        throw error;
      }
      sleep(RenameRetryMs);
    }
  }
}

const LockRetryMs = 25;
const LockStaleMs = 10_000;
const LockTimeoutMs = 5_000;

/**
 * The Stop, SubagentStop and review-gate hooks share one timeout (`timeout` in .claude/settings.json;
 * a test keeps them equal). Everything else is derived from it.
 */
export const HookTimeoutMs = 900_000;
/** Shared deadline of the review gate: lock wait plus every check step, safely below the hook timeout. */
export const GateDeadlineMs = HookTimeoutMs - 60_000;
/** Longest hold of the build lock, and how long a Stop or SubagentStop waiter waits for it. */
const BuildLockStaleMs = HookTimeoutMs + 60_000;
const BuildLockTimeoutMs = HookTimeoutMs - 20_000;

/** Thrown when a shared deadline runs out; the caller turns it into a deny. */
export class DeadlineExceededError extends Error {
  constructor(what) {
    super(`deadline exceeded while ${what}`);
    this.name = 'DeadlineExceededError';
  }
}

/** A deadline `budgetMs` from now. `now` is injectable for tests. */
export function createDeadline(budgetMs, now = Date.now) {
  const end = now() + budgetMs;
  return { remainingMs: () => end - now() };
}

/**
 * Wraps a command runner so each step gets at most the time left on `deadline`.
 * Throws DeadlineExceededError when none is left, or when a step was cut off by the deadline.
 */
export function runWithDeadline(deadline, runner = run) {
  return (command, options = {}) => {
    const budget = deadline.remainingMs();
    if (budget <= 0) {
      throw new DeadlineExceededError('running checks');
    }
    const result = runner(command, { ...options, timeoutMs: Math.min(options.timeoutMs ?? StepTimeoutMs, budget) });
    if (result.timedOut && deadline.remainingMs() <= 0) {
      throw new DeadlineExceededError('running checks');
    }
    return result;
  };
}

/** Runs `action` while holding the lock that serialises builds (`.claude/.state/build.lock`). */
export function withBuildLock(action, root = repoRoot, options = {}) {
  return withLock(path.join(root, '.claude', '.state', 'build'), action, {
    staleMs: BuildLockStaleMs,
    timeoutMs: BuildLockTimeoutMs,
    ...options,
  });
}

/**
 * Runs `action` while holding an exclusive lock file next to `file` (synchronous, cross-process).
 * The lock file holds the owner's pid: a lock whose owner is dead is taken over at once, which covers
 * a killed process (no handler can run while a step blocks the event loop). It is also removed on exit, SIGINT and SIGTERM.
 * `deadline` (see createDeadline) ends the wait early; `now` and `sleep` are injectable for tests.
 */
export function withLock(
  file,
  action,
  { staleMs = LockStaleMs, timeoutMs = LockTimeoutMs, deadline, now = Date.now, sleep = sleepSync } = {},
) {
  const lockFile = `${file}.lock`;
  fs.mkdirSync(path.dirname(lockFile), { recursive: true });
  const giveUpAt = now() + timeoutMs;
  for (;;) {
    try {
      const fd = fs.openSync(lockFile, 'wx');
      fs.writeSync(fd, String(process.pid));
      fs.closeSync(fd);
      break;
    } catch (error) {
      if (error.code !== 'EEXIST' && error.code !== 'EPERM') {
        throw error;
      }
      removeIfAbandoned(lockFile, staleMs, now);
      if (deadline && deadline.remainingMs() <= 0) {
        throw new DeadlineExceededError('waiting for the build lock');
      }
      if (now() > giveUpAt) {
        throw new Error(`could not lock ${path.basename(file)}`);
      }
      sleep(LockRetryMs);
    }
  }
  const release = () => fs.rmSync(lockFile, { force: true });
  const onSignal = (signal) => {
    release();
    process.exit(128 + (signal === 'SIGINT' ? 2 : 15));
  };
  process.once('exit', release);
  process.once('SIGINT', onSignal);
  process.once('SIGTERM', onSignal);
  try {
    return action();
  } finally {
    process.removeListener('exit', release);
    process.removeListener('SIGINT', onSignal);
    process.removeListener('SIGTERM', onSignal);
    release();
  }
}

function sleepSync(ms) {
  Atomics.wait(new Int32Array(new SharedArrayBuffer(4)), 0, 0, ms);
}

function removeIfAbandoned(lockFile, staleMs, now) {
  try {
    if (now() - fs.statSync(lockFile).mtimeMs > staleMs || ownerIsDead(lockFile)) {
      fs.rmSync(lockFile, { force: true });
    }
  } catch {
    // Lock vanished meanwhile: the next attempt takes it.
  }
}

function ownerIsDead(lockFile) {
  const pid = Number.parseInt(fs.readFileSync(lockFile, 'utf8'), 10);
  if (!Number.isInteger(pid) || pid <= 0) {
    return false; // empty or foreign content: only the age decides
  }
  try {
    process.kill(pid, 0);
    return false;
  } catch (error) {
    return error.code === 'ESRCH';
  }
}

/** The `agent` setting (the main session's agent type); local settings win. Empty when unset or unreadable. */
export function readMainAgentType(root = repoRoot) {
  let agent = '';
  for (const file of ['settings.json', 'settings.local.json']) {
    try {
      const value = JSON.parse(fs.readFileSync(path.join(root, '.claude', file), 'utf8')).agent;
      agent = typeof value === 'string' && value ? value : agent;
    } catch {
      // Missing or malformed settings: keep what we have.
    }
  }
  return agent;
}
