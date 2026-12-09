// The words of the swap suggestion chat (docs/ux/swap-suggestions.md, section 4 and 5.1).

export const SWAP_CHAT_NOT_SENT_MESSAGE =
  'The conversation could not be sent. Close and reopen the dialog to start again.';
export const SWAP_CHAT_STALE_MESSAGE = 'This blueprint is no longer waiting for review.';
export const SWAP_CHAT_NOT_CONFIGURED_MESSAGE =
  'The AI model is not set up, so suggestions are not available. You can still type a technology above.';
export const SWAP_CHAT_UNAVAILABLE_MESSAGE = 'The AI model did not answer. Try again.';
export const SWAP_CHAT_INVALID_RESPONSE_MESSAGE =
  'The AI model gave an answer that could not be used. Try again or rephrase.';
export const SWAP_CHAT_MISSING_MESSAGE = 'This planning run no longer exists.';
export const SWAP_CHAT_NETWORK_MESSAGE = 'Could not reach the server. Try again.';
export const SWAP_CHAT_MESSAGE_FALLBACK_ERROR = 'The message is too long.';

export const SWAP_CHAT_HEADING = 'Ask for suggestions';
export const SWAP_CHAT_PRIVACY_NOTE =
  "Your messages, the blueprint and the pool's skill names are sent to the AI model. Nothing is saved until you save the swap.";
export const SWAP_CHAT_EMPTY_TEXT =
  'No suggestions yet. Describe what you want, or leave it empty for general alternatives.';
export const SWAP_CHAT_NO_USABLE_TEXT =
  'No usable suggestions this time. Try other words, or type a technology above.';
export const SWAP_CHAT_LIMIT_TEXT =
  'This conversation has reached its message limit. Pick a suggestion, type your own, or close and reopen the dialog to start again.';
export const SWAP_CHAT_ASKING_LABEL = 'Finding alternatives…';
export const SWAP_CHAT_ASKED_FOR_ALTERNATIVES = 'You asked for alternatives.';
export const SWAP_CHAT_MESSAGE_LABEL = 'Describe what you want (optional)';
export const SWAP_CHAT_MESSAGE_HINT = 'For example: something lighter than Java';

export function swapChatReplyHeading(count: number): string {
  return count === 1 ? '1 suggestion' : `${String(count)} suggestions`;
}

export function swapChatReadyAnnouncement(count: number): string {
  return count === 0 ? 'No usable suggestions this time.' : `${swapChatReplyHeading(count)} ready.`;
}

export function swapChatHoldersText(count: number): string {
  return count === 1
    ? '1 person in the pool holds this skill'
    : `${String(count)} people in the pool hold this skill`;
}

export function swapChatTurnsNote(remaining: number): string {
  return remaining === 1
    ? '1 more message in this conversation.'
    : `${String(remaining)} more messages in this conversation.`;
}

export function swapChatPickedAnnouncement(technology: string, skillName: string): string {
  return `${technology} and ${skillName} are filled in. Save swap to use them.`;
}
