// Shared build/lint/test checks for the Stop and SubagentStop hooks.
// Pure logic: file system, git and process calls are passed in, so it is unit-testable.
import crypto from 'node:crypto';
import path from 'node:path';

export const MaxConsecutiveBlocks = 3;
export const MaxReportedLines = 80;

/** Check sets (sides) with a relevance test on repo-relative paths and the steps to run. */
export function createCheckSets(repoRoot) {
  const webRoot = path.join(repoRoot, 'src', 'web');
  return [
    {
      name: 'backend',
      isRelevant: (file) =>
        !file.startsWith('src/web/') &&
        (/\.(cs|csproj|props|targets|slnx)$/.test(file) ||
          ['global.json', '.editorconfig'].includes(file) ||
          /^src\/Agents\/.*\/Prompts\//.test(file)),
      steps: [
        { label: 'dotnet build', command: 'dotnet build ReqMapper.slnx -nologo -v q -clp:ErrorsOnly', cwd: repoRoot },
        { label: 'dotnet test', command: 'dotnet test --solution ReqMapper.slnx --no-build', cwd: repoRoot },
      ],
    },
    {
      name: 'frontend',
      isRelevant: (file) =>
        file.startsWith('src/web/') &&
        !/^src\/web\/(dist|\.angular|coverage|node_modules)\//.test(file) &&
        /\.(ts|html|scss|css|json|js|mjs)$/.test(file),
      steps: [
        { label: 'prettier check', command: 'npm run format:check', cwd: webRoot },
        { label: 'lint', command: 'npm run lint', cwd: webRoot },
        { label: 'unit tests', command: 'npm run test:ci', cwd: webRoot },
        { label: 'build', command: 'npm run build', cwd: webRoot },
      ],
    },
    {
      name: 'hooks',
      // Hook code, plus the files workspace-budget.test.mjs guards.
      isRelevant: (file) =>
        /^\.claude\/(hooks|agents|skills|rules)\//.test(file) || ['.claude/settings.json', 'CLAUDE.md'].includes(file),
      // The glob, not the directory: Node 24 treats a bare directory as a module.
      steps: [{ label: 'hook tests', command: 'node --test ".claude/hooks/tests/*.test.mjs"', cwd: repoRoot }],
    },
  ];
}

/**
 * Repo-relative paths from `git status --porcelain=v1 -z` output (renames and copies: new path).
 * Entries are NUL-separated and unquoted; a rename is followed by its old path, which is skipped.
 */
export function parseChangedFiles(porcelainZ) {
  const entries = String(porcelainZ ?? '').split('\0');
  const files = [];
  for (let index = 0; index < entries.length; index++) {
    const entry = entries[index];
    if (!/^[ MADRCU?!]{2} /.test(entry)) {
      continue; // empty tail or a stray line
    }
    files.push(entry.slice(3));
    if (/[RC]/.test(entry.slice(0, 2))) {
      index++;
    }
  }
  return files;
}

/** SHA-256 over sorted paths and contents; `readContent(file)` returns a Buffer/string or null if deleted. */
export function fingerprintOf(files, readContent) {
  const hash = crypto.createHash('sha256');
  for (const file of [...files].sort()) {
    hash.update(file);
    hash.update(readContent(file) ?? 'deleted');
  }
  return hash.digest('hex');
}

/**
 * Sides whose relevant files changed since their last green run.
 * Returns [{ checkSet, fingerprint }].
 */
export function findStaleSides(checkSets, changedFiles, lastGreen, readContent) {
  const stale = [];
  for (const checkSet of checkSets) {
    const files = changedFiles.filter(checkSet.isRelevant);
    if (files.length === 0) {
      continue;
    }
    const fingerprint = fingerprintOf(files, readContent);
    if (lastGreen?.[checkSet.name] !== fingerprint) {
      stale.push({ checkSet, fingerprint });
    }
  }
  return stale;
}

/** Keeps the lines that explain a failure (or the last ones), capped. */
export function summarise(output) {
  const lines = String(output ?? '').split(/\r?\n/).filter((line) => line.trim().length > 0);
  const important = lines.filter((line) => /error|fail|warning|should|expected|forbidden|✗|×/i.test(line));
  const selected = important.length > 0 ? important : lines;
  return selected.slice(-MaxReportedLines).join('\n');
}

/** Runs steps in order with the injected `run(command, {cwd})`; returns a failure text or null. */
export function runSteps(steps, run) {
  for (const step of steps) {
    const { ok, output } = run(step.command, { cwd: step.cwd });
    if (!ok) {
      return `check failed at "${step.label}" (${step.command}):\n${summarise(output)}`;
    }
  }
  return null;
}

/**
 * Runs every stale side. Returns { failures: string[], lastGreen } where lastGreen
 * includes the sides that passed.
 */
export function runStaleSides(stale, lastGreen, run) {
  const failures = [];
  let green = { ...lastGreen };
  for (const { checkSet, fingerprint } of stale) {
    const failure = runSteps(checkSet.steps, run);
    if (failure) {
      failures.push(`${checkSet.name} ${failure}`);
    } else {
      green = { ...green, [checkSet.name]: fingerprint };
    }
  }
  return { failures, lastGreen: green };
}

/**
 * Maps failures to a hook result.
 * Returns { output, consecutiveBlocks }: output is the JSON object to print, or null to exit silently.
 */
export function decideStopOutcome(failures, consecutiveBlocks = 0) {
  if (failures.length === 0) {
    return { output: null, consecutiveBlocks: 0 };
  }
  const blocks = consecutiveBlocks + 1;
  if (blocks > MaxConsecutiveBlocks) {
    return {
      consecutiveBlocks: 0,
      output: {
        systemMessage:
          `Checks are still failing after ${MaxConsecutiveBlocks} attempts. ` +
          'Stopping so you can decide how to proceed:\n\n' + failures.join('\n\n'),
      },
    };
  }
  return {
    consecutiveBlocks: blocks,
    output: {
      decision: 'block',
      reason:
        'Automatic verification failed. Fix the cause (do not suppress warnings, skip tests or ' +
        'weaken rules), then finish your turn again.\n\n' + failures.join('\n\n'),
    },
  };
}

/** Record of the sides checked in one Stop run: `{ at, sides: { backend: 'green'|'red' } }`. */
export function summariseRun(stale, failures, at) {
  const sides = {};
  for (const { checkSet } of stale) {
    sides[checkSet.name] = failures.some((failure) => failure.startsWith(`${checkSet.name} `)) ? 'red' : 'green';
  }
  return { at, sides };
}

/** `summariseRun` result laid over the previous record: a green run of a side clears its earlier red. */
export function mergeRun(previous, run) {
  return { at: run.at, sides: { ...previous?.sides, ...run.sides } };
}
