// Hook event trace, I/O part: appends to `.claude/.state/hook-events.jsonl` (gitignored). Never throws.
import fs from 'node:fs';
import path from 'node:path';
import { appendCapped, buildTraceEvent } from './hook-trace.mjs';
import { currentBranch } from './progress-store.mjs';

export function traceFile(root) {
  return path.join(root, '.claude', '.state', 'hook-events.jsonl');
}

/** Best effort: a trace problem must never fail a hook. */
export function traceHook(root, { script, input, result }) {
  try {
    const file = traceFile(root);
    const event = buildTraceEvent({ now: new Date().toISOString(), script, input, branch: currentBranch(root), result });
    let existing = '';
    try {
      existing = fs.readFileSync(file, 'utf8');
    } catch {
      // First event.
    }
    fs.mkdirSync(path.dirname(file), { recursive: true });
    fs.writeFileSync(file, appendCapped(existing, JSON.stringify(event)));
  } catch {
    // Tracing is diagnostics only.
  }
}
