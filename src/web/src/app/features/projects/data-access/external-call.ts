import { type ExternalCall } from '../models/planning.model';

/** The event name the API gives a call an agent makes to an external tool. */
export const EXTERNAL_CALL_EVENT = 'external-call';

/** More calls than this in one run are ignored, so a bad payload cannot make the list grow without bound. */
export const MAX_EXTERNAL_CALLS = 200;

function hasType(value: object, key: string, type: 'string' | 'number'): boolean {
  return key in value && typeof Reflect.get(value, key) === type;
}

function isExternalCall(value: unknown): value is ExternalCall {
  return (
    typeof value === 'object' &&
    value !== null &&
    hasType(value, 'stage', 'string') &&
    hasType(value, 'agentName', 'string') &&
    hasType(value, 'agentDisplayName', 'string') &&
    hasType(value, 'sourceDisplayName', 'string') &&
    hasType(value, 'toolName', 'string') &&
    hasType(value, 'toolKind', 'string') &&
    hasType(value, 'callNumber', 'number') &&
    hasType(value, 'status', 'string')
  );
}

/** Reads the data of an `external-call` event; anything that is not one is null (and is ignored). */
export function parseExternalCall(data: string): ExternalCall | null {
  try {
    const parsed: unknown = JSON.parse(data);
    return isExternalCall(parsed) ? parsed : null;
  } catch {
    return null;
  }
}

/**
 * Folds one call into the list. A call replaces the call with the same agent and number, so a
 * status change or a replay after a reconnect changes the line in place and never adds one.
 */
export function applyExternalCall(
  calls: readonly ExternalCall[],
  update: ExternalCall,
): readonly ExternalCall[] {
  const index = calls.findIndex(
    (call) => call.agentName === update.agentName && call.callNumber === update.callNumber,
  );
  if (index >= 0) {
    return calls.map((call, position) => (position === index ? update : call));
  }
  return calls.length >= MAX_EXTERNAL_CALLS ? calls : [...calls, update];
}
