// PostToolUse hook (Edit/Write/MultiEdit): formats the file Claude just changed.
// Formatting only: correctness (build, lint, tests) is checked once per turn by verify-on-stop.mjs.
// Never blocks; a formatter failure is reported but the edit stands.
import fs from 'node:fs';
import path from 'node:path';
import { readHookInput, repoRoot, run, toRepoPath } from './lib.mjs';

const webRoot = path.join(repoRoot, 'src', 'web');
const prettierCli = path.join(webRoot, 'node_modules', 'prettier', 'bin', 'prettier.cjs');

const input = await readHookInput();
const repoPath = toRepoPath(input.tool_input?.file_path);

if (repoPath && fs.existsSync(path.join(repoRoot, repoPath))) {
  const result = formatterFor(repoPath)?.();
  if (result && !result.ok) {
    process.stderr.write(`Formatter reported a problem for ${repoPath}:\n${result.output.slice(-2000)}\n`);
  }
}

function formatterFor(file) {
  if (file.endsWith('.cs')) {
    // Folder mode formats whitespace without loading the solution, so it takes about a second.
    return () => run(`dotnet format whitespace . --folder --include "${file}"`);
  }
  if (file.startsWith('src/web/') && /\.(ts|html|scss|css|json|js|mjs)$/.test(file) && fs.existsSync(prettierCli)) {
    const webRelative = path.relative(webRoot, path.join(repoRoot, file));
    return () => run(`node "${prettierCli}" --write --log-level warn "${webRelative}"`, { cwd: webRoot });
  }
  return null;
}
