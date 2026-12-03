import { HttpErrorResponse } from '@angular/common/http';
import {
  isValidationProblem,
  problemCodeFrom,
  problemFromError,
} from '../../../core/http/problem-details';
import {
  ESTIMATE_CONFLICT_MESSAGE,
  ESTIMATE_INVALID_MESSAGE,
  ESTIMATE_PROJECT_GONE_MESSAGE,
  ESTIMATE_SAVE_FAILED_MESSAGE,
  ESTIMATE_UNKNOWN_TASK_MESSAGE,
} from './plan-messages';

/**
 * What the plan view does after a failed estimate change:
 * - `invalid`: show `message` under the hours field, the editor stays open;
 * - `reload`: show `message` in the alert area, read the latest version, close the editor;
 * - `failed`: show `message` in the alert area, the editor stays open with its value;
 * - `gone`: the project no longer exists: show `message` with a link back to the projects, close
 *   the editor, read nothing.
 */
export type EstimateErrorEffect = 'invalid' | 'reload' | 'failed' | 'gone';

export interface EstimateError {
  readonly effect: EstimateErrorEffect;
  readonly message: string;
  /** The API's own words, shown below the alert text when it adds something. */
  readonly detail: string | null;
}

/** `GET latest` answers 404 `Plans.NoPlanYet` when the project has no plan version yet: not an error. */
export function isNoPlanYet(error: unknown): boolean {
  return (
    error instanceof HttpErrorResponse &&
    error.status === 404 &&
    problemCodeFrom(error) === 'Plans.NoPlanYet'
  );
}

/** A read answers 400 when a filter value is invalid (for example a person deleted since). */
export function isInvalidFilter(error: unknown): boolean {
  return error instanceof HttpErrorResponse && error.status === 400;
}

function validationMessageOf(error: HttpErrorResponse): string | null {
  const problem = problemFromError(error);
  if (!isValidationProblem(problem)) {
    return null;
  }
  const errors: Partial<Record<string, string[]>> = problem.errors;
  return errors['estimatedHours']?.at(0) ?? Object.values(errors).at(0)?.at(0) ?? null;
}

function badRequestOf(error: HttpErrorResponse): EstimateError {
  const detail = problemFromError(error)?.detail ?? null;
  if (problemCodeFrom(error) === 'Plans.UnknownTask') {
    return { effect: 'reload', message: ESTIMATE_UNKNOWN_TASK_MESSAGE, detail };
  }
  return {
    effect: 'invalid',
    message: validationMessageOf(error) ?? detail ?? ESTIMATE_INVALID_MESSAGE,
    detail: null,
  };
}

/**
 * 400 `Plans.UnknownTask` (has a `code`) or a validation 400 (`errors.estimatedHours`, no `code`),
 * 404 `Plans.VersionNotFound` and 409 `Plans.VersionStale` (reload), any other 404 (the project is
 * gone), anything else.
 */
export function classifyEstimateError(error: unknown): EstimateError {
  if (error instanceof HttpErrorResponse) {
    if (error.status === 400) {
      return badRequestOf(error);
    }
    if (error.status === 404 && problemCodeFrom(error) !== 'Plans.VersionNotFound') {
      return { effect: 'gone', message: ESTIMATE_PROJECT_GONE_MESSAGE, detail: null };
    }
    if (error.status === 404 || error.status === 409) {
      return { effect: 'reload', message: ESTIMATE_CONFLICT_MESSAGE, detail: null };
    }
  }
  return { effect: 'failed', message: ESTIMATE_SAVE_FAILED_MESSAGE, detail: null };
}
