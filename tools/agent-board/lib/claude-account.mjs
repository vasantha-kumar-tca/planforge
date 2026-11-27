// Read-only check of the currently signed-in Claude Code account via `claude auth status --json`
// with ~/.claude.json oauthAccount metadata as a safe display-only fallback. Never returns tokens.
import { execFile } from 'node:child_process';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';

const CommandTimeoutMs = 20_000;

/** Combines `claude auth status --json` output with optional ~/.claude.json oauthAccount metadata. */
export function normalizeAccountInfo(cliStatus, claudeConfig = null) {
  const status = cliStatus && typeof cliStatus === 'object' ? cliStatus : {};
  const oauth = claudeConfig?.oauthAccount && typeof claudeConfig.oauthAccount === 'object'
    ? claudeConfig.oauthAccount
    : null;
  const loggedIn = Boolean(status.loggedIn);
  return {
    checkedAt: Date.now(),
    loggedIn,
    email: pickString(status.email, loggedIn ? oauth?.emailAddress : null),
    displayName: pickString(status.displayName, loggedIn ? oauth?.displayName : null),
    orgName: pickString(status.orgName, loggedIn ? oauth?.organizationName : null),
    subscriptionType: pickString(status.subscriptionType),
    authMethod: pickString(status.authMethod),
    apiProvider: pickString(status.apiProvider),
    error: null,
  };
}

/** Queries the local Claude Code CLI for the active signed-in account. */
export async function getClaudeAccount() {
  try {
    const raw = await runClaudeAuthStatus();
    const parsed = JSON.parse(raw);
    const config = readClaudeConfig();
    return normalizeAccountInfo(parsed, config);
  } catch (error) {
    return {
      checkedAt: Date.now(),
      loggedIn: false,
      email: null,
      displayName: null,
      orgName: null,
      subscriptionType: null,
      authMethod: null,
      apiProvider: null,
      error: error.code === 'ENOENT'
        ? 'Claude Code CLI (`claude`) was not found on PATH.'
        : (error.message || 'Could not check Claude account status.'),
    };
  }
}

function runClaudeAuthStatus() {
  const isWindows = process.platform === 'win32';
  const file = isWindows ? (process.env.ComSpec ?? 'cmd.exe') : 'claude';
  const args = isWindows ? ['/d', '/s', '/c', 'claude auth status --json'] : ['auth', 'status', '--json'];
  return new Promise((resolve, reject) => {
    execFile(file, args, { timeout: CommandTimeoutMs, windowsHide: true }, (error, stdout, stderr) => {
      if (stdout && stdout.trim().startsWith('{')) {
        return resolve(stdout.trim());
      }
      if (error) {
        return reject(new Error(stderr?.trim() || error.message));
      }
      return resolve(stdout.trim());
    });
  });
}

function readClaudeConfig() {
  try {
    return JSON.parse(fs.readFileSync(path.join(os.homedir(), '.claude.json'), 'utf8'));
  } catch {
    return null;
  }
}

function pickString(...values) {
  for (const value of values) {
    if (typeof value === 'string' && value.trim()) return value.trim();
  }
  return null;
}
