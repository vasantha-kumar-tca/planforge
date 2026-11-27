// Runs the real Claude Code CLI in a pseudo-terminal so the browser can show and drive it.
// It uses the user's own Claude Code login, exactly as if they had typed `claude` themselves.
import pty from '@lydell/node-pty';

const MaxScrollbackChars = 400_000;
const SafeSessionId = /^[A-Za-z0-9_-]{1,128}$/;

/** Builds the `claude` CLI arguments for a new, continued, or specific resumed session. */
export function buildClaudeArgs({ agent = null, resume = false, sessionId = null } = {}) {
  const args = agent ? ['--agent', agent] : [];
  if (typeof sessionId === 'string' && SafeSessionId.test(sessionId)) {
    args.push('--resume', sessionId);
  } else if (resume) {
    args.push('--continue');
  }
  return args;
}

export class ClaudeTerminal {
  #process = null;
  #scrollback = '';
  #listeners = new Set();

  /** agent: the main-session agent to start as, or null for Claude Code's default. */
  constructor({ cwd, agent }) {
    this.cwd = cwd;
    this.agent = agent;
    this.cols = 120;
    this.rows = 32;
  }

  get isRunning() {
    return this.#process !== null;
  }

  get scrollback() {
    return this.#scrollback;
  }

  /** listener receives { type: 'data', data } or { type: 'status', running, exitCode? } */
  subscribe(listener) {
    this.#listeners.add(listener);
    return () => this.#listeners.delete(listener);
  }

  start({ resume = false, sessionId = null } = {}) {
    if (this.#process) {
      return;
    }
    const args = buildClaudeArgs({ agent: this.agent, resume, sessionId });
    const isWindows = process.platform === 'win32';
    const file = isWindows ? (process.env.ComSpec ?? 'cmd.exe') : 'claude';
    const fileArgs = isWindows ? ['/d', '/s', '/c', ['claude', ...args].join(' ')] : args;

    this.#scrollback = '';
    this.#process = pty.spawn(file, fileArgs, {
      name: 'xterm-256color',
      cols: this.cols,
      rows: this.rows,
      cwd: this.cwd,
      env: { ...process.env, FORCE_COLOR: '1' },
    });
    this.#process.onData((data) => {
      this.#scrollback = (this.#scrollback + data).slice(-MaxScrollbackChars);
      this.#emit({ type: 'data', data });
    });
    this.#process.onExit(({ exitCode }) => {
      this.#process = null;
      this.#emit({ type: 'status', running: false, exitCode });
    });
    this.#emit({ type: 'status', running: true });
  }

  write(data) {
    this.#process?.write(data);
  }

  resize(cols, rows) {
    this.cols = Math.max(20, Math.min(400, cols | 0));
    this.rows = Math.max(5, Math.min(200, rows | 0));
    this.#process?.resize(this.cols, this.rows);
  }

  stop() {
    this.#process?.kill();
  }

  #emit(message) {
    for (const listener of this.#listeners) {
      listener(message);
    }
  }
}
