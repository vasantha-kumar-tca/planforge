import { HttpErrorResponse } from '@angular/common/http';
import { isValidationProblem, problemCodeFrom } from '../../../core/http/problem-details';
import {
  BLUEPRINT_CHAT_INVALID_RESPONSE_MESSAGE,
  BLUEPRINT_CHAT_MESSAGE_FALLBACK_ERROR,
  BLUEPRINT_CHAT_MISSING_MESSAGE,
  BLUEPRINT_CHAT_NETWORK_MESSAGE,
  BLUEPRINT_CHAT_NOT_CONFIGURED_MESSAGE,
  BLUEPRINT_CHAT_NOT_SENT_MESSAGE,
  BLUEPRINT_CHAT_STALE_MESSAGE,
  BLUEPRINT_CHAT_UNAVAILABLE_MESSAGE,
} from './blueprint-discussion-messages';

/** The button an error entry offers: send the same message again, start over, or none. */
export type BlueprintChatErrorAction = 'retry' | 'startOver' | 'none';

/** What a failed ask means: a sentence in the log, a field error or the limit. */
export type BlueprintChatFailure =
  | { readonly kind: 'entry'; readonly message: string; readonly action: BlueprintChatErrorAction }
  | { readonly kind: 'field'; readonly message: string }
  | { readonly kind: 'limit' };

const TOO_MANY_TURNS_CODE = 'BlueprintDiscussion.TooManyTurns';
const NOT_CONFIGURED_CODE = 'BlueprintDiscussion.LlmNotConfigured';
const INVALID_RESPONSE_CODE = 'BlueprintDiscussion.InvalidModelResponse';

function entry(message: string, action: BlueprintChatErrorAction): BlueprintChatFailure {
  return { kind: 'entry', message, action };
}

function classifyBadRequest(error: HttpErrorResponse): BlueprintChatFailure {
  if (problemCodeFrom(error) === TOO_MANY_TURNS_CODE) {
    return { kind: 'limit' };
  }
  const body: unknown = error.error;
  if (isValidationProblem(body) && 'message' in body.errors) {
    return {
      kind: 'field',
      message: body.errors['message'].at(0) ?? BLUEPRINT_CHAT_MESSAGE_FALLBACK_ERROR,
    };
  }
  return entry(BLUEPRINT_CHAT_NOT_SENT_MESSAGE, 'startOver');
}

function classifyUnavailable(code: string | null): BlueprintChatFailure {
  switch (code) {
    case NOT_CONFIGURED_CODE:
      return entry(BLUEPRINT_CHAT_NOT_CONFIGURED_MESSAGE, 'none');
    case INVALID_RESPONSE_CODE:
      return entry(BLUEPRINT_CHAT_INVALID_RESPONSE_MESSAGE, 'retry');
    default:
      return entry(BLUEPRINT_CHAT_UNAVAILABLE_MESSAGE, 'retry');
  }
}

/** Turns a failed blueprint discussion call into words (docs/ux/blueprint-discussion.md, section 4). */
export function classifyBlueprintChatError(error: unknown): BlueprintChatFailure {
  if (!(error instanceof HttpErrorResponse)) {
    return entry(BLUEPRINT_CHAT_NETWORK_MESSAGE, 'retry');
  }
  switch (error.status) {
    case 400:
      return classifyBadRequest(error);
    case 404:
      return entry(BLUEPRINT_CHAT_MISSING_MESSAGE, 'none');
    case 409:
      return entry(BLUEPRINT_CHAT_STALE_MESSAGE, 'none');
    case 503:
      return classifyUnavailable(problemCodeFrom(error));
    default:
      return entry(BLUEPRINT_CHAT_NETWORK_MESSAGE, 'retry');
  }
}
