import { HttpErrorResponse } from '@angular/common/http';
import { classifySaveError, classifyUploadError, isNotFound } from './project-errors';
import {
  UPLOAD_NETWORK_MESSAGE,
  UPLOAD_PROJECT_GONE_MESSAGE,
  UPLOAD_SERVER_MESSAGE,
} from './projects-messages';

function http(status: number, error: unknown = null): HttpErrorResponse {
  return new HttpErrorResponse({ status, error });
}

describe('classifySaveError', () => {
  it('keeps the API field errors of a 400 as they came', () => {
    const errors = { name: ['Enter a project name.'] };

    expect(classifySaveError(http(400, { title: 'Problem', status: 400, errors }))).toEqual({
      fieldErrors: errors,
      failure: null,
    });
  });

  it('calls a 400 without errors unreadable', () => {
    expect(classifySaveError(http(400, { title: 'Problem', status: 400, detail: 'Bad' }))).toEqual({
      fieldErrors: {},
      failure: 'unreadable',
    });
  });

  it('calls a 404 a project that is gone', () => {
    expect(classifySaveError(http(404)).failure).toBe('projectGone');
  });

  it.each([0, 500, 503])('calls status %s unreachable', (status) => {
    expect(classifySaveError(http(status)).failure).toBe('unreachable');
  });

  it('calls a non-HTTP error unreachable', () => {
    expect(classifySaveError(new Error('boom')).failure).toBe('unreachable');
  });
});

describe('isNotFound', () => {
  it('is true only for an HTTP 404', () => {
    expect(isNotFound(http(404))).toBe(true);
    expect(isNotFound(http(500))).toBe(false);
    expect(isNotFound(new Error('404'))).toBe(false);
  });
});

describe('classifyUploadError', () => {
  it('shows the API message of a 413 and leaves no row', () => {
    const body = {
      title: 'Problem',
      status: 413,
      detail: 'The file is larger than the 100 MB limit.',
    };

    expect(classifyUploadError(http(413, body))).toEqual({
      kind: 'rejected',
      message: 'The file is larger than the 100 MB limit.',
    });
  });

  it('shows errors.content of a 400 and leaves no row', () => {
    const body = { title: 'Problem', status: 400, errors: { content: ['The document is empty.'] } };

    expect(classifyUploadError(http(400, body))).toEqual({
      kind: 'rejected',
      message: 'The document is empty.',
    });
  });

  it('falls back to the first message of another error key', () => {
    const body = { title: 'Problem', status: 400, errors: { other: ['Something else.'] } };

    expect(classifyUploadError(http(400, body))).toEqual({
      kind: 'rejected',
      message: 'Something else.',
    });
  });

  it('turns a 400 without any message into a Failed row', () => {
    expect(classifyUploadError(http(400, { title: 'Problem', status: 400 }))).toEqual({
      kind: 'failed',
      message: UPLOAD_SERVER_MESSAGE,
      retryable: false,
    });
  });

  it('offers a retry after a lost connection', () => {
    expect(classifyUploadError(http(0))).toEqual({
      kind: 'failed',
      message: UPLOAD_NETWORK_MESSAGE,
      retryable: true,
    });
  });

  it('says the project is gone for a 404', () => {
    expect(classifyUploadError(http(404))).toEqual({
      kind: 'failed',
      message: UPLOAD_PROJECT_GONE_MESSAGE,
      retryable: false,
    });
  });

  it.each([500, 502])('says the document could not be added for status %s', (status) => {
    expect(classifyUploadError(http(status))).toEqual({
      kind: 'failed',
      message: UPLOAD_SERVER_MESSAGE,
      retryable: false,
    });
  });

  it('treats an unknown error like a server failure', () => {
    expect(classifyUploadError('boom')).toEqual({
      kind: 'failed',
      message: UPLOAD_SERVER_MESSAGE,
      retryable: false,
    });
  });
});
