import { HttpErrorResponse } from '@angular/common/http';
import { problemCodeFrom, problemFromError } from '../../../core/http/problem-details';
import { type WhatIfChange } from '../models/what-if.model';
import { RUN_IN_PROGRESS_MESSAGE } from './plan-messages';
import {
  WHAT_IF_FIELD_ERROR,
  WHAT_IF_INVALID_RESPONSE_MESSAGE,
  WHAT_IF_MISSING_MESSAGE,
  WHAT_IF_NETWORK_MESSAGE,
  WHAT_IF_NOT_CONFIGURED_MESSAGE,
  WHAT_IF_REJECTED_HEADING,
  WHAT_IF_STALE_MESSAGE,
  WHAT_IF_UNAVAILABLE_MESSAGE,
  whatIfNotCurrentMessage,
} from './what-if-messages';
import { rejectionText } from './what-if-view';

/** What the user can do about a failure: nothing, ask again, or read the plan again. */
export type WhatIfErrorAction = 'none' | 'retry' | 'reload';

/** A failed parse, check or apply: the sentence, what to offer and, for a rejected apply, why each change failed. */
export interface WhatIfError {
  /** A 400 on the message itself belongs under the input, not in the log. */
  readonly field: boolean;
  /** The preview is out of date: the plan moved on. */
  readonly stale: boolean;
  readonly message: string;
  readonly action: WhatIfErrorAction;
  readonly rejected: readonly string[];
}

const NO_REJECTED: readonly string[] = [];

function failure(
  message: string,
  action: WhatIfErrorAction,
  extra: Partial<WhatIfError> = {},
): WhatIfError {
  return { field: false, stale: false, message, action, rejected: NO_REJECTED, ...extra };
}

/** `rejected` is the list of change responses the API sends with `WhatIf.ChangesRejected`. */
function rejectedTextsOf(error: HttpErrorResponse): readonly string[] {
  const body: unknown = error.error;
  if (typeof body !== 'object' || body === null || !('rejected' in body)) {
    return NO_REJECTED;
  }
  const rejected: unknown = body.rejected;
  return Array.isArray(rejected)
    ? rejected.filter(isRejectedChange).map((change) => rejectionText(change))
    : NO_REJECTED;
}

function isRejectedChange(value: unknown): value is WhatIfChange {
  return typeof value === 'object' && value !== null && 'kind' in value && 'status' in value;
}

function classifyConflict(error: HttpErrorResponse, currentNumber: number): WhatIfError {
  const code = problemCodeFrom(error);
  if (code === 'Plans.RunInProgress') {
    return failure(problemFromError(error)?.detail ?? RUN_IN_PROGRESS_MESSAGE, 'none');
  }
  return code === 'WhatIf.VersionNotCurrent'
    ? failure(whatIfNotCurrentMessage(currentNumber), 'none')
    : failure(WHAT_IF_STALE_MESSAGE, 'reload', { stale: true });
}

function classifyUnavailable(code: string | null): WhatIfError {
  switch (code) {
    case 'WhatIf.LlmNotConfigured':
      return failure(WHAT_IF_NOT_CONFIGURED_MESSAGE, 'none');
    case 'WhatIf.InvalidModelResponse':
      return failure(WHAT_IF_INVALID_RESPONSE_MESSAGE, 'retry');
    default:
      return failure(WHAT_IF_UNAVAILABLE_MESSAGE, 'retry');
  }
}

/**
 * Turns a failed What-If call into words (docs/ux/what-if-chat.md, section 4). `shownNumber` is the
 * version on screen, for "not the current version".
 */
export function classifyWhatIfError(error: unknown, shownNumber: number): WhatIfError {
  if (!(error instanceof HttpErrorResponse)) {
    return failure(WHAT_IF_NETWORK_MESSAGE, 'retry');
  }
  const code = problemCodeFrom(error);
  switch (error.status) {
    case 400:
      return code === 'WhatIf.ChangesRejected'
        ? failure(WHAT_IF_REJECTED_HEADING, 'none', { rejected: rejectedTextsOf(error) })
        : failure(WHAT_IF_FIELD_ERROR, 'none', { field: true });
    case 404:
      return failure(WHAT_IF_MISSING_MESSAGE, 'none');
    case 409:
      return classifyConflict(error, shownNumber);
    case 503:
      return classifyUnavailable(code);
    default:
      return problemFromError(error) === null
        ? failure(WHAT_IF_NETWORK_MESSAGE, 'retry')
        : failure(WHAT_IF_UNAVAILABLE_MESSAGE, 'retry');
  }
}
