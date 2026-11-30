import { HttpErrorResponse } from '@angular/common/http';
import { isValidationProblem, problemFromError } from '../../../core/http/problem-details';
import {
  UPLOAD_NETWORK_MESSAGE,
  UPLOAD_PROJECT_GONE_MESSAGE,
  UPLOAD_SERVER_MESSAGE,
} from './projects-messages';

/** Messages per field, keyed exactly as the API's `errors` object: `name`, `durationWeeks`. */
export type FieldErrors = Readonly<Partial<Record<string, readonly string[]>>>;

/** Why a save did not happen when the API gave no field errors. */
export type SaveFailure = 'unreadable' | 'unreachable' | 'projectGone';

export interface SaveError {
  readonly fieldErrors: FieldErrors;
  readonly failure: SaveFailure | null;
}

/**
 * Sorts a failed save into what the form can show: the API's field errors (a 400 with `errors`),
 * a deleted project (404, only an edit can meet it), or a message for everything else.
 */
export function classifySaveError(error: unknown): SaveError {
  if (error instanceof HttpErrorResponse) {
    if (error.status === 404) {
      return { fieldErrors: {}, failure: 'projectGone' };
    }
    if (error.status === 400) {
      const problem = problemFromError(error);
      if (isValidationProblem(problem) && Object.keys(problem.errors).length > 0) {
        return { fieldErrors: problem.errors, failure: null };
      }
      return { fieldErrors: {}, failure: 'unreadable' };
    }
  }
  return { fieldErrors: {}, failure: 'unreachable' };
}

export function isNotFound(error: unknown): boolean {
  return error instanceof HttpErrorResponse && error.status === 404;
}

/** How a failed upload is shown: no row (`rejected`) or a Failed row (`failed`). */
export type UploadError =
  | { readonly kind: 'rejected'; readonly message: string }
  | { readonly kind: 'failed'; readonly message: string; readonly retryable: boolean };

const REJECTED_STATUSES: readonly number[] = [400, 413];
const CONTENT_KEY = 'content';

/** The API's own words for a rejected upload: `errors.content` for a 400, `detail` otherwise. */
function apiMessageOf(error: HttpErrorResponse): string | null {
  const problem = problemFromError(error);
  if (isValidationProblem(problem)) {
    const content = Object.entries(problem.errors).find(([key]) => key === CONTENT_KEY)?.[1];
    return (content ?? Object.values(problem.errors).at(0))?.at(0) ?? null;
  }
  return problem?.detail ?? null;
}

/**
 * Sorts a failed upload: 400 (empty) and 413 (too large) leave no row and show the API's
 * message at the upload control; everything else becomes a Failed row. Only a lost
 * connection can be retried as is.
 */
export function classifyUploadError(error: unknown): UploadError {
  if (!(error instanceof HttpErrorResponse)) {
    return { kind: 'failed', message: UPLOAD_SERVER_MESSAGE, retryable: false };
  }
  const apiMessage = REJECTED_STATUSES.includes(error.status) ? apiMessageOf(error) : null;
  if (apiMessage !== null) {
    return { kind: 'rejected', message: apiMessage };
  }
  if (error.status === 0) {
    return { kind: 'failed', message: UPLOAD_NETWORK_MESSAGE, retryable: true };
  }
  const message = error.status === 404 ? UPLOAD_PROJECT_GONE_MESSAGE : UPLOAD_SERVER_MESSAGE;
  return { kind: 'failed', message, retryable: false };
}
