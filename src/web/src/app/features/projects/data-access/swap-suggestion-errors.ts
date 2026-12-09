import { HttpErrorResponse } from '@angular/common/http';
import { isValidationProblem, problemCodeFrom } from '../../../core/http/problem-details';
import {
  SWAP_CHAT_INVALID_RESPONSE_MESSAGE,
  SWAP_CHAT_MESSAGE_FALLBACK_ERROR,
  SWAP_CHAT_MISSING_MESSAGE,
  SWAP_CHAT_NETWORK_MESSAGE,
  SWAP_CHAT_NOT_CONFIGURED_MESSAGE,
  SWAP_CHAT_NOT_SENT_MESSAGE,
  SWAP_CHAT_STALE_MESSAGE,
  SWAP_CHAT_UNAVAILABLE_MESSAGE,
} from './swap-suggestion-messages';

/** What a failed ask means: a sentence in the log (with or without Try again), a field error or the limit. */
export type SwapChatFailure =
  | { readonly kind: 'entry'; readonly message: string; readonly retryable: boolean }
  | { readonly kind: 'field'; readonly message: string }
  | { readonly kind: 'limit' };

const TOO_MANY_TURNS_CODE = 'SwapSuggestions.TooManyTurns';
const NOT_CONFIGURED_CODE = 'SwapSuggestions.LlmNotConfigured';
const INVALID_RESPONSE_CODE = 'SwapSuggestions.InvalidModelResponse';

function entry(message: string, retryable: boolean): SwapChatFailure {
  return { kind: 'entry', message, retryable };
}

function firstMessage(messages: readonly string[]): string {
  return messages.at(0) ?? SWAP_CHAT_MESSAGE_FALLBACK_ERROR;
}

function classifyBadRequest(error: HttpErrorResponse): SwapChatFailure {
  if (problemCodeFrom(error) === TOO_MANY_TURNS_CODE) {
    return { kind: 'limit' };
  }
  const body: unknown = error.error;
  if (isValidationProblem(body) && 'message' in body.errors) {
    return {
      kind: 'field',
      message: firstMessage(body.errors['message']),
    };
  }
  return entry(SWAP_CHAT_NOT_SENT_MESSAGE, false);
}

function classifyUnavailable(code: string | null): SwapChatFailure {
  switch (code) {
    case NOT_CONFIGURED_CODE:
      return entry(SWAP_CHAT_NOT_CONFIGURED_MESSAGE, false);
    case INVALID_RESPONSE_CODE:
      return entry(SWAP_CHAT_INVALID_RESPONSE_MESSAGE, true);
    default:
      return entry(SWAP_CHAT_UNAVAILABLE_MESSAGE, true);
  }
}

/** Turns a failed swap suggestion call into words (docs/ux/swap-suggestions.md, section 4). */
export function classifySwapChatError(error: unknown): SwapChatFailure {
  if (!(error instanceof HttpErrorResponse)) {
    return entry(SWAP_CHAT_NETWORK_MESSAGE, true);
  }
  switch (error.status) {
    case 400:
      return classifyBadRequest(error);
    case 404:
      return entry(SWAP_CHAT_MISSING_MESSAGE, false);
    case 409:
      return entry(SWAP_CHAT_STALE_MESSAGE, false);
    case 503:
      return classifyUnavailable(problemCodeFrom(error));
    default:
      return entry(SWAP_CHAT_NETWORK_MESSAGE, true);
  }
}
