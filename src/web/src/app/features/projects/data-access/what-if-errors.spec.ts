import { HttpErrorResponse } from '@angular/common/http';
import { leaveChange } from '../testing/what-if.testing';
import { RUN_IN_PROGRESS_MESSAGE } from './plan-messages';
import { classifyWhatIfError } from './what-if-errors';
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

function failure(status: number, body: object | null = null): HttpErrorResponse {
  return new HttpErrorResponse({ status, error: body });
}

function problem(status: number, code: string): HttpErrorResponse {
  return failure(status, { title: 'Problem', status, code });
}

describe('classifyWhatIfError', () => {
  it('puts a 400 on the message under the input', () => {
    const error = classifyWhatIfError(failure(400, { title: 'Bad', status: 400 }), 3);

    expect(error).toMatchObject({ field: true, message: WHAT_IF_FIELD_ERROR, action: 'none' });
  });

  it('lists why each change was rejected', () => {
    const rejected = [
      leaveChange({ status: 'rejected', rejectionReason: 'LeaveLongerThanProject' }),
    ];
    const error = classifyWhatIfError(
      failure(400, { title: 'Rejected', status: 400, code: 'WhatIf.ChangesRejected', rejected }),
      3,
    );

    expect(error.message).toBe(WHAT_IF_REJECTED_HEADING);
    expect(error.rejected).toEqual(['The leave is longer than the project.']);
    expect(error.field).toBe(false);
  });

  it('lists nothing when the rejected extension is missing or not a list', () => {
    const missing = problem(400, 'WhatIf.ChangesRejected');
    const wrong = failure(400, {
      title: 'Rejected',
      status: 400,
      code: 'WhatIf.ChangesRejected',
      rejected: 'x',
    });

    expect(classifyWhatIfError(missing, 3).rejected).toEqual([]);
    expect(classifyWhatIfError(wrong, 3).rejected).toEqual([]);
  });

  it('says a missing plan is gone', () => {
    expect(classifyWhatIfError(failure(404), 3).message).toBe(WHAT_IF_MISSING_MESSAGE);
  });

  it('says an older version cannot be changed, with its number', () => {
    const error = classifyWhatIfError(problem(409, 'WhatIf.VersionNotCurrent'), 2);

    expect(error.message).toBe(whatIfNotCurrentMessage(2));
    expect(error.action).toBe('none');
  });

  it.each(['WhatIf.PreviewStale', 'Plans.VersionStale'])('offers a reload for %s', (code) => {
    const error = classifyWhatIfError(problem(409, code), 3);

    expect(error).toMatchObject({ stale: true, action: 'reload', message: WHAT_IF_STALE_MESSAGE });
  });

  it('says a running planning run blocks the change, in the API sentence', () => {
    const error = classifyWhatIfError(
      failure(409, {
        title: 'Conflict',
        status: 409,
        code: 'Plans.RunInProgress',
        detail: 'Wait.',
      }),
      3,
    );

    expect(error).toMatchObject({ stale: false, action: 'none', message: 'Wait.' });
  });

  it('uses the standard run-in-progress sentence when the API sends none', () => {
    const error = classifyWhatIfError(problem(409, 'Plans.RunInProgress'), 3);

    expect(error).toMatchObject({ stale: false, action: 'none', message: RUN_IN_PROGRESS_MESSAGE });
  });

  it('says the model is not set up, with nothing to retry', () => {
    const error = classifyWhatIfError(problem(503, 'WhatIf.LlmNotConfigured'), 3);

    expect(error).toMatchObject({ message: WHAT_IF_NOT_CONFIGURED_MESSAGE, action: 'none' });
  });

  it('offers a retry when the model did not answer', () => {
    const error = classifyWhatIfError(problem(503, 'WhatIf.LlmUnavailable'), 3);

    expect(error).toMatchObject({ message: WHAT_IF_UNAVAILABLE_MESSAGE, action: 'retry' });
  });

  it('offers a retry when the answer could not be used', () => {
    const error = classifyWhatIfError(problem(503, 'WhatIf.InvalidModelResponse'), 3);

    expect(error).toMatchObject({ message: WHAT_IF_INVALID_RESPONSE_MESSAGE, action: 'retry' });
  });

  it('offers a retry when the server cannot be reached', () => {
    expect(classifyWhatIfError(failure(0), 3)).toMatchObject({
      message: WHAT_IF_NETWORK_MESSAGE,
      action: 'retry',
    });
    expect(classifyWhatIfError(new Error('boom'), 3).message).toBe(WHAT_IF_NETWORK_MESSAGE);
  });

  it('treats another failure that carries a problem as the model not answering', () => {
    const error = classifyWhatIfError(failure(500, { title: 'Oops', status: 500 }), 3);

    expect(error.message).toBe(WHAT_IF_UNAVAILABLE_MESSAGE);
  });
});
