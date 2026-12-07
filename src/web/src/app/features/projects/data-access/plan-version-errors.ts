import { HttpErrorResponse } from '@angular/common/http';
import { problemCodeFrom, problemFromError } from '../../../core/http/problem-details';
import {
  COMPARE_FAILED_MESSAGE,
  COMPARE_SAME_VERSION_MESSAGE,
  RESTORE_FAILED_MESSAGE,
  RESTORE_STALE_MESSAGE,
} from './plan-version-messages';

/** What a failed restore means: the plan moved on (`stale`, offer Reload) or it could not be done (`failed`). */
export interface RestoreError {
  readonly effect: 'stale' | 'failed';
  readonly message: string;
}

/** 409 `Plans.VersionStale` is `stale`; 400 `Plans.RestoreCurrentVersion` shows the API's own sentence; anything else `failed`. */
export function classifyRestoreError(error: unknown): RestoreError {
  if (error instanceof HttpErrorResponse) {
    if (error.status === 409) {
      return { effect: 'stale', message: RESTORE_STALE_MESSAGE };
    }
    const detail = problemFromError(error)?.detail ?? null;
    if (error.status === 400 && detail !== null) {
      return { effect: 'failed', message: detail };
    }
  }
  return { effect: 'failed', message: RESTORE_FAILED_MESSAGE };
}

/** The sentence under a failed comparison: 400 `Plans.CompareSameVersion` has its own. */
export function compareErrorMessageOf(error: unknown): string {
  return error instanceof HttpErrorResponse &&
    error.status === 400 &&
    problemCodeFrom(error) === 'Plans.CompareSameVersion'
    ? COMPARE_SAME_VERSION_MESSAGE
    : COMPARE_FAILED_MESSAGE;
}

/** Reading one version answers 404 when it is not in this project. */
export function isVersionMissing(error: unknown): boolean {
  return error instanceof HttpErrorResponse && error.status === 404;
}
