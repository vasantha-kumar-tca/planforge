import { type AgentText } from '../models/planning.model';

/** The event name the API gives agent draft text, on the planning and the commentary streams. */
export const AGENT_TEXT_EVENT = 'agent-text';

/** Lines beyond this index are ignored, so a bad payload cannot make the draft grow without bound. */
export const MAX_DRAFT_LINES = 500;

function hasType(value: object, key: string, type: 'string' | 'number'): boolean {
  return key in value && typeof Reflect.get(value, key) === type;
}

function isAgentText(value: unknown): value is AgentText {
  return (
    typeof value === 'object' &&
    value !== null &&
    hasType(value, 'stage', 'string') &&
    hasType(value, 'agentName', 'string') &&
    hasType(value, 'attempt', 'number') &&
    hasType(value, 'line', 'number') &&
    hasType(value, 'text', 'string')
  );
}

/** Reads the data of an `agent-text` event; anything that is not one is null (and is ignored). */
export function parseAgentText(data: string): AgentText | null {
  try {
    const parsed: unknown = JSON.parse(data);
    return isAgentText(parsed) ? parsed : null;
  } catch {
    return null;
  }
}

/** The draft of one stage (or of one commentary request): its lines, by index. */
export interface AgentDraft {
  readonly stage: string;
  readonly attempt: number;
  readonly lines: readonly string[];
}

/**
 * Folds one update into a draft. The server numbers lines from 1; a line replaces the line with the
 * same number, so a repeat or a replay after a reconnect changes nothing; a higher attempt starts
 * the draft again; an update from an older attempt is dropped.
 */
export function applyAgentText(draft: AgentDraft | null, update: AgentText): AgentDraft {
  const isValidLine =
    Number.isInteger(update.line) && update.line >= 1 && update.line <= MAX_DRAFT_LINES;
  const base =
    draft !== null && draft.stage === update.stage && draft.attempt >= update.attempt
      ? draft
      : { stage: update.stage, attempt: update.attempt, lines: [] };
  if (!isValidLine || update.attempt < base.attempt) {
    return base;
  }
  const lines = Array.from(
    { length: Math.max(base.lines.length, update.line) },
    (_, index) => base.lines[index] ?? '',
  );
  lines[update.line - 1] = update.text;
  return { ...base, lines };
}
