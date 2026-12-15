import { HttpErrorResponse } from '@angular/common/http';
import {
  isValidationProblem,
  problemCodeFrom,
  problemFromError,
} from '../../../core/http/problem-details';
import { type CommentaryUnavailableReason } from '../models/plan.model';
import { type RisksUnavailableReason } from '../models/risk.model';
import {
  APPLY_CONFLICT_MESSAGE,
  APPLY_FAILED_MESSAGE,
  APPLY_UNAVAILABLE_MESSAGE,
  ESTIMATE_CONFLICT_MESSAGE,
  ESTIMATE_INVALID_MESSAGE,
  ESTIMATE_PROJECT_GONE_MESSAGE,
  ESTIMATE_SAVE_FAILED_MESSAGE,
  ESTIMATE_UNKNOWN_TASK_MESSAGE,
  PIN_CONFLICT_MESSAGE,
  PIN_INVALID_MESSAGE,
  PIN_SAVE_FAILED_MESSAGE,
  RUN_IN_PROGRESS_MESSAGE,
  UNPIN_FAILED_MESSAGE,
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
  /** The API refused because a new run is running: the page reads the run again. */
  readonly runInProgress?: true;
}

/** 409 `Plans.RunInProgress`: the latest run is Running, so the plan is read-only. */
function runInProgressOf(error: HttpErrorResponse): EstimateError | null {
  if (error.status !== 409 || problemCodeFrom(error) !== 'Plans.RunInProgress') {
    return null;
  }
  const message = problemFromError(error)?.detail ?? RUN_IN_PROGRESS_MESSAGE;
  return { effect: 'failed', message, detail: null, runInProgress: true };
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
 * 409 `Plans.RunInProgress` (a new run is running) is `failed` with the API's sentence. 400 `Plans.UnknownTask` (has a `code`) or a validation 400 (`errors.estimatedHours`, no `code`),
 * 404 `Plans.VersionNotFound` and 409 `Plans.VersionStale` (reload), any other 404 (the project is
 * gone), anything else.
 */
export function classifyEstimateError(error: unknown): EstimateError {
  if (error instanceof HttpErrorResponse) {
    const refused = runInProgressOf(error);
    if (refused !== null) {
      return refused;
    }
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

/** The three writes that are not an estimate edit; each has its own words. */
export type PlanWriteKind = 'pin' | 'unpin' | 'apply';

const CONFLICT_MESSAGE: Readonly<Record<PlanWriteKind, string>> = {
  pin: PIN_CONFLICT_MESSAGE,
  unpin: PIN_CONFLICT_MESSAGE,
  apply: APPLY_CONFLICT_MESSAGE,
};

const FAILED_MESSAGE: Readonly<Record<PlanWriteKind, string>> = {
  pin: PIN_SAVE_FAILED_MESSAGE,
  unpin: UNPIN_FAILED_MESSAGE,
  apply: APPLY_FAILED_MESSAGE,
};

function firstValidationMessage(error: HttpErrorResponse): string | null {
  const problem = problemFromError(error);
  if (!isValidationProblem(problem)) {
    return null;
  }
  const errors: Partial<Record<string, string[]>> = problem.errors;
  return Object.values(errors).at(0)?.at(0) ?? null;
}

function pinBadRequestOf(error: HttpErrorResponse): EstimateError {
  const detail = problemFromError(error)?.detail ?? null;
  if (problemCodeFrom(error) === 'Plans.UnknownTask') {
    return { effect: 'reload', message: ESTIMATE_UNKNOWN_TASK_MESSAGE, detail };
  }
  return {
    effect: 'invalid',
    message: firstValidationMessage(error) ?? detail ?? PIN_INVALID_MESSAGE,
    detail: null,
  };
}

/**
 * What the Plan tab does after a failed pin, unpin or apply. 400: `invalid` with the API's message
 * (an unknown task is `reload`); 409 and 404 `Plans.VersionNotFound`: `reload` with the words of the
 * write; 404 `Plans.SuggestionNotFound`: `reload`, the suggestion is gone; any other 404: the project
 * is `gone`; anything else `failed`.
 */
export function classifyPlanWriteError(error: unknown, kind: PlanWriteKind): EstimateError {
  if (!(error instanceof HttpErrorResponse)) {
    return { effect: 'failed', message: FAILED_MESSAGE[kind], detail: null };
  }
  if (error.status === 400) {
    return pinBadRequestOf(error);
  }
  if (error.status === 404 || error.status === 409) {
    return runInProgressOf(error) ?? missingOrConflictOf(error, kind);
  }
  return { effect: 'failed', message: FAILED_MESSAGE[kind], detail: null };
}

function missingOrConflictOf(error: HttpErrorResponse, kind: PlanWriteKind): EstimateError {
  const code = problemCodeFrom(error);
  if (error.status === 404 && code === 'Plans.SuggestionNotFound') {
    return { effect: 'reload', message: APPLY_UNAVAILABLE_MESSAGE, detail: null };
  }
  if (error.status === 404 && code !== 'Plans.VersionNotFound') {
    return { effect: 'gone', message: ESTIMATE_PROJECT_GONE_MESSAGE, detail: null };
  }
  const message =
    error.status === 404 && kind === 'apply' ? APPLY_UNAVAILABLE_MESSAGE : CONFLICT_MESSAGE[kind];
  return { effect: 'reload', message, detail: null };
}

/**
 * Why a commentary request failed. Only `Plans.CommentaryLlmNotConfigured` is "not configured":
 * retrying cannot help. Every other failure (503 unavailable or invalid, a network error) can be tried again.
 */
export function commentaryUnavailableReasonOf(error: unknown): CommentaryUnavailableReason {
  return error instanceof HttpErrorResponse &&
    error.status === 503 &&
    problemCodeFrom(error) === 'Plans.CommentaryLlmNotConfigured'
    ? 'NotConfigured'
    : 'Failed';
}

/** `POST commentary` answers 404 when the version is no longer there. */
export function isCommentaryVersionGone(error: unknown): boolean {
  return error instanceof HttpErrorResponse && error.status === 404;
}

/** Why a risk review request failed: only `Plans.RiskReviewLlmNotConfigured` cannot be fixed by trying again. */
export function risksUnavailableReasonOf(error: unknown): RisksUnavailableReason {
  return error instanceof HttpErrorResponse &&
    error.status === 503 &&
    problemCodeFrom(error) === 'Plans.RiskReviewLlmNotConfigured'
    ? 'NotConfigured'
    : 'Failed';
}

/** `POST risk-review` answers 404 when the version is no longer there. */
export function isRiskReviewVersionGone(error: unknown): boolean {
  return error instanceof HttpErrorResponse && error.status === 404;
}
