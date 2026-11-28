import { HttpErrorResponse } from '@angular/common/http';
import {
  isValidationProblem,
  problemCodeFrom,
  problemFromError,
} from '../../../core/http/problem-details';
import { type FieldErrors } from './models/field-errors.model';
import {
  ALIAS_SAVE_FAILED_MESSAGE,
  ALREADY_HANDLED_MESSAGE,
  GROUP_GONE_MESSAGE,
  SKILL_ALIAS_CODES,
  type SuggestFailure,
  confirmFailedMessage,
  rejectFailedMessage,
} from './skill-alias-messages';

/** Confirm or Reject on a suggestion card. */
export type SuggestionAction = 'confirm' | 'reject';

/** Why saving an alias group did not happen: field errors, one message, or "the group is gone". */
export interface AliasSaveError {
  readonly fieldErrors: FieldErrors;
  readonly message: string | null;
  readonly isGone: boolean;
}

export function isNotFound(error: unknown): boolean {
  return error instanceof HttpErrorResponse && error.status === 404;
}

function isConflict(error: unknown): boolean {
  return error instanceof HttpErrorResponse && error.status === 409;
}

/** The API's own sentence for a problem (ProblemDetails `detail`), or null when it sent none. */
function detailOf(error: unknown): string | null {
  return problemFromError(error)?.detail ?? null;
}

/**
 * Sorts a failed alias group save into what the dialog shows: the API's field errors, "the group is
 * gone" (404, only an edit can meet it), or one message (the API's 409 text, or a general one).
 */
export function classifyAliasSaveError(error: unknown): AliasSaveError {
  if (isNotFound(error)) {
    return { fieldErrors: {}, message: null, isGone: true };
  }
  if (error instanceof HttpErrorResponse && error.status === 400) {
    const problem = problemFromError(error);
    if (isValidationProblem(problem) && Object.keys(problem.errors).length > 0) {
      return { fieldErrors: problem.errors, message: null, isGone: false };
    }
  }
  const message = isConflict(error) ? detailOf(error) : null;
  return { fieldErrors: {}, message: message ?? ALIAS_SAVE_FAILED_MESSAGE, isGone: false };
}

/** The alert for a failed "Suggest aliases", chosen from the problem's `code`, never its text. */
export function classifySuggestError(error: unknown): SuggestFailure {
  switch (problemCodeFrom(error)) {
    case SKILL_ALIAS_CODES.llmNotConfigured:
      return 'notConfigured';
    case SKILL_ALIAS_CODES.llmUnavailable:
      return 'unavailable';
    case SKILL_ALIAS_CODES.invalidModelResponse:
      return 'invalidResponse';
    default:
      return 'unreachable';
  }
}

/** The status line when the group was already handled or deleted elsewhere, else null. */
export function staleSuggestionMessage(error: unknown): string | null {
  if (isNotFound(error)) {
    return GROUP_GONE_MESSAGE;
  }
  const alreadyHandled =
    isConflict(error) && problemCodeFrom(error) === SKILL_ALIAS_CODES.notSuggested;
  return alreadyHandled ? ALREADY_HANDLED_MESSAGE : null;
}

/** The line under a card: the API's 409 text when it sent one, else "Could not ... Try again." */
export function suggestionFailureMessage(
  error: unknown,
  action: SuggestionAction,
  name: string,
): string {
  const apiText = isConflict(error) ? detailOf(error) : null;
  if (apiText !== null) {
    return apiText;
  }
  return action === 'confirm' ? confirmFailedMessage(name) : rejectFailedMessage(name);
}
