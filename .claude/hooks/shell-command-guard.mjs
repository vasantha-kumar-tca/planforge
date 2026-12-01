// Pure decisions for the Bash PreToolUse hook: no fs, process or clock access.
// Blocks commands that hang on this Windows machine (Store python alias, wmic).

const wrappers = new Set(['sudo', 'env', 'command', 'exec', 'time', 'nohup', 'nice', 'builtin', 'timeout', 'xargs']);
const python = /^(python|python\d+(\.\d+)*|py|pip|pip\d+(\.\d+)*)$/;

const pythonAdvice =
  'Python is not part of this toolchain and `python`/`py` on Windows hang (Store alias, stdin). ' +
  'Use a dotnet test helper, a Node one-off (`node -e "..."` or a .mjs file), or the existing test tooling.';
const wmicAdvice = '`wmic` is deprecated and hangs. Use `tasklist` / `taskkill //PID <pid>` (only PIDs you started).';

/** Splits a shell command into command segments at unquoted boundaries; skips heredoc bodies. */
export function splitSegments(command) {
  const segments = [];
  let current = '';
  let quote = null;
  let heredocEnd = null;
  const pendingHeredocs = [];
  const lines = String(command).split('\n');
  for (const [index, line] of lines.entries()) {
    if (heredocEnd !== null) {
      if (line.trim() === heredocEnd) {
        heredocEnd = pendingHeredocs.shift() ?? null;
      }
      continue;
    }
    for (let i = 0; i < line.length; i++) {
      const ch = line[i];
      if (quote) {
        if (ch === '\\' && quote === '"') {
          current += ch + (line[++i] ?? '');
          continue;
        }
        if (ch === quote) quote = null;
        current += ch;
      } else if (ch === "'" || ch === '"') {
        quote = ch;
        current += ch;
      } else if (ch === '\\') {
        current += ch + (line[++i] ?? '');
      } else if (';&|(){}`'.includes(ch)) {
        segments.push(current);
        current = '';
      } else {
        current += ch;
      }
    }
    for (const match of line.matchAll(/<<-?\s*(['"]?)([A-Za-z_]\w*)\1/g)) {
      if (heredocEnd === null) heredocEnd = match[2];
      else pendingHeredocs.push(match[2]);
    }
    if (!quote || index === lines.length - 1) {
      segments.push(current);
      current = '';
    } else {
      current += '\n';
    }
  }
  return segments;
}

// Options that take a separate argument, per wrapper (attached forms like -n1 need no handling).
const optionArguments = {
  timeout: new Set(['-s', '-k']),
  xargs: new Set(['-n', '-I', '-L', '-P', '-s', '-d', '-E', '-a']),
};

/** Program name of a segment: skips env assignments, wrappers with their options, directory and .exe. */
export function programOf(segment) {
  const tokens = segment.trim().split(/\s+/).filter(Boolean);
  let wrapper = null;
  let skipNext = false;
  let durationPending = false;
  for (const token of tokens) {
    if (skipNext) {
      skipNext = false;
    } else if (wrapper !== null && token.startsWith('-')) {
      skipNext = optionArguments[wrapper]?.has(token) ?? false;
    } else if (durationPending) {
      durationPending = false;
    } else if (/^[A-Za-z_]\w*=/.test(token)) {
      continue;
    } else if (wrappers.has(token)) {
      wrapper = token;
      durationPending = token === 'timeout';
    } else {
      const name = token.replace(/^['"]|['"]$/g, '').split(/[\\/]/).pop().toLowerCase();
      return name.replace(/\.exe$/, '');
    }
  }
  return null;
}

/** Returns a block reason for a hanging command, or null when the command is allowed. */
export function checkCommand(command) {
  for (const segment of splitSegments(command ?? '')) {
    const program = programOf(segment);
    if (program === null) continue;
    if (python.test(program)) return pythonAdvice;
    if (program === 'wmic') return wmicAdvice;
  }
  return null;
}
