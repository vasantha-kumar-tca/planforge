// Shared helpers for ReqMapper's Claude Code hooks.
import { spawnSync } from 'node:child_process';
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

/** Kills a command that runs longer than this; stays below the 60 s hook timeout in settings.json. */
const CommandTimeoutMs = 30_000;

/**
 * Runs a shell command and returns { ok, output, timedOut } with stdout and stderr combined.
 * A shell is used so that npm/npx resolve to their .cmd shims on Windows.
 */
export function run(command, { cwd = repoRoot, timeoutMs = CommandTimeoutMs } = {}) {
  const result = spawnSync(command, {
    cwd,
    shell: true,
    encoding: 'utf8',
    timeout: timeoutMs,
    killSignal: 'SIGKILL',
    maxBuffer: 64 * 1024 * 1024,
    env: { ...process.env, DOTNET_NOLOGO: '1', NO_COLOR: '1', FORCE_COLOR: '0' },
  });
  const timedOut = result.error?.code === 'ETIMEDOUT';
  const output = `${result.stdout ?? ''}${result.stderr ?? ''}${result.error ? `\n${result.error.message}` : ''}`;
  return { ok: result.status === 0, output, timedOut };
}
