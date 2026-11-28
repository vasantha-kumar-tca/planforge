// Pure: the final report of a stopped subagent, from its transcript (JSONL text). The SubagentStop input has
// no `last_assistant_message` for background runs; the report is the last SubagentHandback tool input, else
// the last assistant text. Returns null when there is none. Malformed lines are skipped.
export const HandbackTool = 'SubagentHandback';

export function reportFromTranscript(jsonl) {
  let handback = null;
  let text = null;
  for (const line of String(jsonl ?? '').split(/\r?\n/)) {
    for (const block of assistantBlocks(line)) {
      if (block.type === 'tool_use' && block.name === HandbackTool && typeof block.input?.message === 'string') {
        handback = block.input.message;
      } else if (block.type === 'text' && typeof block.text === 'string' && block.text.trim()) {
        text = block.text;
      }
    }
  }
  return handback?.trim() ? handback : text;
}

function assistantBlocks(line) {
  try {
    const message = JSON.parse(line)?.message;
    return message?.role === 'assistant' && Array.isArray(message.content) ? message.content : [];
  } catch {
    return [];
  }
}
