// The words of the blueprint discussion (docs/ux/blueprint-discussion.md, sections 4 and 5.2).

export const BLUEPRINT_CHAT_NOT_SENT_MESSAGE =
  'The conversation could not be sent. Start a new conversation to try again.';
export const BLUEPRINT_CHAT_STALE_MESSAGE = 'This blueprint is no longer waiting for review.';
export const BLUEPRINT_CHAT_NOT_CONFIGURED_MESSAGE =
  'The AI model is not set up, so the discussion is not available. You can still swap choices and approve.';
export const BLUEPRINT_CHAT_UNAVAILABLE_MESSAGE = 'The AI model did not answer. Try again.';
export const BLUEPRINT_CHAT_INVALID_RESPONSE_MESSAGE =
  'The AI model gave an answer that could not be used. Try again or rephrase.';
export const BLUEPRINT_CHAT_MISSING_MESSAGE = 'This planning run no longer exists.';
export const BLUEPRINT_CHAT_NETWORK_MESSAGE = 'Could not reach the server. Try again.';
export const BLUEPRINT_CHAT_MESSAGE_FALLBACK_ERROR = 'The message could not be used.';

/** Shown beside Give feedback when the blueprint carries no discussion limits. */
export const BLUEPRINT_CHAT_UNAVAILABLE_NOTE =
  'Feedback is available while the blueprint waits for review.';

export function blueprintChatMessageHint(maxCharacters: number): string {
  return `Up to ${String(maxCharacters)} characters.`;
}

export function blueprintChatTooLongMessage(maxCharacters: number): string {
  return `Write a message of up to ${String(maxCharacters)} characters.`;
}

export const BLUEPRINT_CHAT_TITLE = 'Discuss the blueprint';
export const BLUEPRINT_CHAT_INTRO =
  "Ask why a choice was made or say what you would change. Your messages, the blueprint and the pool's skill names are sent to the AI model. Accepted changes become pending swaps until you approve.";
export const BLUEPRINT_CHAT_EMPTY_TEXT =
  'No messages yet. For example: Why was Kubernetes chosen? or We cannot use Java; what else fits?';
export const BLUEPRINT_CHAT_THINKING_LABEL = 'ReqMapper is thinking…';
export const BLUEPRINT_CHAT_LIMIT_TEXT =
  'This conversation has reached its message limit. Accept a change, or start a new conversation.';
export const BLUEPRINT_CHAT_ACCEPTED_TEXT = 'Accepted. Pending until you approve.';

export function blueprintChatProposedHeading(count: number): string {
  return count === 1 ? '1 proposed change' : `${String(count)} proposed changes`;
}

export function blueprintChatReadyAnnouncement(count: number): string {
  return `Answer ready, ${blueprintChatProposedHeading(count)}.`;
}

export function blueprintChatHoldersText(count: number): string {
  return count === 1
    ? '1 person in the pool holds this skill'
    : `${String(count)} people in the pool hold this skill`;
}

export function blueprintChatTurnsNote(remaining: number): string {
  return remaining === 1
    ? '1 more message in this conversation.'
    : `${String(remaining)} more messages in this conversation.`;
}

/** The turns note before the first answer: how many messages the conversation can hold. */
export function blueprintChatTurnsAllowedNote(maxTurns: number): string {
  return maxTurns === 1
    ? 'Up to 1 message in this conversation.'
    : `Up to ${String(maxTurns)} messages in this conversation.`;
}

export function blueprintChatLeftOutText(layer: string): string {
  return `A change to ${layer} was left out: ${layer} is Mandated by your requirements. Use Swap ${layer} if you need to replace it.`;
}

export const BLUEPRINT_CHAT_GAP_TEXT = 'Potential skill gap';

export function blueprintChatReplaceText(current: string, technology: string): string {
  return `Replace ${current} with ${technology}`;
}

export function blueprintChatAcceptLabel(technology: string, layer: string): string {
  return `Accept ${technology} for ${layer}`;
}

export function blueprintChatUndoLabel(technology: string, layer: string): string {
  return `Undo ${technology} for ${layer}`;
}

export function blueprintChatAcceptedAnnouncement(
  technology: string,
  layer: string,
  swapCount: number,
): string {
  const pending = swapCount === 1 ? '1 swap pending' : `${String(swapCount)} swaps pending`;
  return `${technology} for ${layer} accepted. ${pending}.`;
}

export function blueprintChatUndoneAnnouncement(layer: string): string {
  return `${layer} change undone.`;
}
