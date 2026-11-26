// Stop hook: before Claude ends a turn, build and test whatever source changed.
//
// It avoids unnecessary builds:
//   - Only backend or frontend checks run, depending on which files changed.
//   - Docs, Markdown (except agent prompts) and Claude config never trigger a build.
//   - A fingerprint of the changed files' contents is stored after a green run, so an
//     unchanged working tree is never checked twice.
//   - A clean working tree (everything committed) is not checked.
//
// On failure it blocks the turn from ending and gives Claude the error output.
// Loop guard: after MaxConsecutiveBlocks failed attempts in a row it lets the turn end
// with a warning, so a problem Claude cannot fix goes back to the user.
import crypto from 'node:crypto';
import fs from 'node:fs';
import path from 'node:path';
import { readHookInput, repoRoot, run } from './lib.mjs';

const MaxConsecutiveBlocks = 3;
const MaxReportedLines = 80;
const stateFile = path.join(repoRoot, '.claude', '.state', 'verify-state.json');
const webRoot = path.join(repoRoot, 'src', 'web');

const checkSets = [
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
];

const input = await readHookInput();
const state = readState();
if (!input.stop_hook_active) {
  state.consecutiveBlocks = 0;
}

const changedFiles = listChangedFiles();
const failures = [];

for (const checkSet of checkSets) {
  const files = changedFiles.filter(checkSet.isRelevant);
  if (files.length === 0) {
    continue;
  }
  const fingerprint = fingerprintOf(files);
  if (state.lastGreen?.[checkSet.name] === fingerprint) {
    continue;
  }
  const failure = runSteps(checkSet.steps);
  if (failure) {
    failures.push(`${checkSet.name} ${failure}`);
  } else {
    state.lastGreen = { ...state.lastGreen, [checkSet.name]: fingerprint };
  }
}

if (failures.length === 0) {
  state.consecutiveBlocks = 0;
  writeState(state);
  process.exit(0);
}

state.consecutiveBlocks = (state.consecutiveBlocks ?? 0) + 1;
writeState(state);

if (state.consecutiveBlocks > MaxConsecutiveBlocks) {
  state.consecutiveBlocks = 0;
  writeState(state);
  console.log(
    JSON.stringify({
      systemMessage:
        `Checks are still failing after ${MaxConsecutiveBlocks} attempts. ` +
        'Stopping so you can decide how to proceed:\n\n' + failures.join('\n\n'),
    }),
  );
  process.exit(0);
}

console.log(
  JSON.stringify({
    decision: 'block',
    reason:
      'Automatic verification failed. Fix the cause (do not suppress warnings, skip tests or ' +
      'weaken rules), then finish your turn again.\n\n' + failures.join('\n\n'),
  }),
);

function listChangedFiles() {
  const { ok, output } = run('git status --porcelain=v1 -uall');
  if (!ok) {
    return [];
  }
  return output
    .split('\n')
    .filter((line) => /^[ MADRCU?!]{2} /.test(line)) // skip git warnings mixed into the output
    .map((line) => line.slice(3).split(' -> ').at(-1).replace(/^"|"$/g, ''));
}

function fingerprintOf(files) {
  const hash = crypto.createHash('sha256');
  for (const file of [...files].sort()) {
    const absolute = path.join(repoRoot, file);
    hash.update(file);
    hash.update(fs.existsSync(absolute) ? fs.readFileSync(absolute) : 'deleted');
  }
  return hash.digest('hex');
}

function runSteps(steps) {
  for (const step of steps) {
    const { ok, output } = run(step.command, { cwd: step.cwd });
    if (!ok) {
      return `check failed at "${step.label}" (${step.command}):\n${summarise(output)}`;
    }
  }
  return null;
}

function summarise(output) {
  const lines = output.split(/\r?\n/).filter((line) => line.trim().length > 0);
  const important = lines.filter((line) => /error|fail|warning|should|expected|forbidden|✗|×/i.test(line));
  const selected = important.length > 0 ? important : lines;
  return selected.slice(-MaxReportedLines).join('\n');
}

function readState() {
  try {
    return JSON.parse(fs.readFileSync(stateFile, 'utf8'));
  } catch {
    return {};
  }
}

function writeState(value) {
  fs.mkdirSync(path.dirname(stateFile), { recursive: true });
  fs.writeFileSync(stateFile, JSON.stringify(value, null, 2));
}
