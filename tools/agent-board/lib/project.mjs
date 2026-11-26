// Works out which project the board watches, so each repository's board needs no setup:
// an explicit --project path wins; otherwise the nearest folder (walking up) that has a .claude/
// directory, starting from where the board was launched, then from where the board lives.
import fs from 'node:fs';
import path from 'node:path';

export function resolveProjectRoot({ explicit, startDirs }) {
  if (explicit) {
    const root = path.resolve(explicit);
    if (!fs.existsSync(root)) {
      throw new Error(`Project folder not found: ${root}`);
    }
    return root;
  }
  for (const start of startDirs) {
    const found = findUp(path.resolve(start));
    if (found) {
      return found;
    }
  }
  throw new Error('No project found. Run the board inside a repository that has a .claude folder, or pass --project <path>.');
}

function findUp(dir) {
  let current = dir;
  while (true) {
    if (fs.existsSync(path.join(current, '.claude')) && fs.statSync(path.join(current, '.claude')).isDirectory()) {
      return current;
    }
    const parent = path.dirname(current);
    if (parent === current) {
      return null;
    }
    current = parent;
  }
}
