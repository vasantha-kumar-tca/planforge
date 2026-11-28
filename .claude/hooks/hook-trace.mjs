// Hook event trace, pure part: one metadata-only JSON line per progress hook call, and the line cap.
// Only identifiers and key names are kept; prompt, report, tool output and file contents never enter a line.
export const MaxTraceLines = 200;
const MaxFieldChars = 300;

/** Short single-line string, or null when the value is not a string. */
function idField(value) {
  return typeof value === 'string' ? value.slice(0, MaxFieldChars) : null;
}

/** `result` is a short status written by the hook itself ("closed seq 3", "no match", "threw: ..."). */
export function buildTraceEvent({ now, script, input, branch, result }) {
  const data = input !== null && typeof input === 'object' && !Array.isArray(input) ? input : {};
  return {
    at: now,
    event: idField(data.hook_event_name),
    script,
    sessionId: idField(data.session_id),
    agentId: idField(data.agent_id),
    agentType: idField(data.agent_type),
    toolUseId: idField(data.tool_use_id),
    inputKeys: Object.keys(data).slice(0, 50),
    cwd: idField(data.cwd),
    branch: idField(branch),
    result: idField(result) ?? 'unknown',
  };
}

/** Appends `line` to the file text and keeps only the last `max` non-empty lines. */
export function appendCapped(existing, line, max = MaxTraceLines) {
  const lines = String(existing ?? '').split('\n').filter(Boolean);
  lines.push(line);
  return `${lines.slice(-max).join('\n')}\n`;
}
