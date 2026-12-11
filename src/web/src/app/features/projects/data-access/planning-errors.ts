import { HttpErrorResponse } from '@angular/common/http';
import {
  isValidationProblem,
  problemCodeFrom,
  problemFromError,
} from '../../../core/http/problem-details';
import {
  APPROVE_FAILED_MESSAGE,
  BLUEPRINT_CHANGED_MESSAGE,
  NOT_RESUMABLE_MESSAGE,
  RETRY_FAILED_MESSAGE,
  RUN_GONE_MESSAGE,
  START_FAILED_MESSAGE,
  START_PROJECT_GONE_MESSAGE,
} from './planning-messages';

/**
 * What the planning section does after a failed action besides showing `message`:
 * `reload` asks the API for the latest run, `gone` shows the empty state, `projectGone` says the
 * project itself is gone (the message gets a link back to the projects), `notResumable` replaces
 * Retry by Start new run, `refreshBlueprint` offers Refresh blueprint, `inDialog` keeps the planning
 * scope dialog open to show the message.
 */
export type PlanningErrorEffect =
  'none' | 'reload' | 'gone' | 'projectGone' | 'notResumable' | 'refreshBlueprint' | 'inDialog';

export interface PlanningActionError {
  readonly message: string;
  readonly effect: PlanningErrorEffect;
}

/** The API's own words (`detail`), or the fallback when it gave none. */
function apiMessageOf(error: HttpErrorResponse, fallback: string): string {
  return problemFromError(error)?.detail ?? fallback;
}

/** The first message of a 400 validation problem, for example `errors.technology[0]`. */
function validationMessageOf(error: HttpErrorResponse): string | null {
  const problem = problemFromError(error);
  return isValidationProblem(problem) ? (Object.values(problem.errors).at(0)?.at(0) ?? null) : null;
}

/** The API code of a start refused because the chosen scope has no members to plan with. */
const SCOPE_HAS_NO_MEMBERS_CODE = 'Planning.ScopeHasNoMembers';

/**
 * Start planning and Start new run: 404, 409 and 422 carry the API's message. A refused scope
 * (400, or 422 with no members) and an unreachable API stay in the scope dialog.
 */
export function classifyStartError(error: unknown): PlanningActionError {
  if (error instanceof HttpErrorResponse) {
    if (error.status === 404) {
      return { message: START_PROJECT_GONE_MESSAGE, effect: 'projectGone' };
    }
    if (error.status === 409) {
      return { message: apiMessageOf(error, START_FAILED_MESSAGE), effect: 'reload' };
    }
    if (error.status === 400 || problemCodeFrom(error) === SCOPE_HAS_NO_MEMBERS_CODE) {
      return {
        message: validationMessageOf(error) ?? apiMessageOf(error, START_FAILED_MESSAGE),
        effect: 'inDialog',
      };
    }
    if (error.status === 422) {
      return { message: apiMessageOf(error, START_FAILED_MESSAGE), effect: 'none' };
    }
  }
  return { message: START_FAILED_MESSAGE, effect: 'inDialog' };
}

export function classifyRetryError(error: unknown): PlanningActionError {
  if (error instanceof HttpErrorResponse) {
    if (error.status === 404) {
      return { message: RUN_GONE_MESSAGE, effect: 'gone' };
    }
    if (error.status === 409) {
      return problemCodeFrom(error) === 'Planning.RunNotResumable'
        ? { message: apiMessageOf(error, NOT_RESUMABLE_MESSAGE), effect: 'notResumable' }
        : { message: apiMessageOf(error, RETRY_FAILED_MESSAGE), effect: 'reload' };
    }
  }
  return { message: RETRY_FAILED_MESSAGE, effect: 'none' };
}

export function classifyApproveError(error: unknown): PlanningActionError {
  if (error instanceof HttpErrorResponse) {
    if (error.status === 404) {
      return { message: RUN_GONE_MESSAGE, effect: 'gone' };
    }
    if (error.status === 409) {
      return { message: apiMessageOf(error, APPROVE_FAILED_MESSAGE), effect: 'reload' };
    }
    if (error.status === 400) {
      return classifyBadApprove(error);
    }
  }
  return { message: APPROVE_FAILED_MESSAGE, effect: 'none' };
}

function classifyBadApprove(error: HttpErrorResponse): PlanningActionError {
  if (problemCodeFrom(error) === 'Planning.UnknownBlueprintLayer') {
    const detail = problemFromError(error)?.detail;
    return {
      message:
        detail === undefined ? BLUEPRINT_CHANGED_MESSAGE : `${BLUEPRINT_CHANGED_MESSAGE} ${detail}`,
      effect: 'refreshBlueprint',
    };
  }
  return {
    message: validationMessageOf(error) ?? apiMessageOf(error, APPROVE_FAILED_MESSAGE),
    effect: 'none',
  };
}
