import { HttpErrorResponse } from '@angular/common/http';
import {
  classifyRestoreError,
  compareErrorMessageOf,
  isVersionMissing,
} from './plan-version-errors';
import {
  COMPARE_FAILED_MESSAGE,
  COMPARE_SAME_VERSION_MESSAGE,
  RESTORE_FAILED_MESSAGE,
  RESTORE_STALE_MESSAGE,
} from './plan-version-messages';

function failure(status: number, body: object | null = null): HttpErrorResponse {
  return new HttpErrorResponse({ status, error: body });
}

describe('plan version errors', () => {
  describe('classifyRestoreError', () => {
    it('treats 409 as a plan that moved on', () => {
      expect(classifyRestoreError(failure(409))).toEqual({
        effect: 'stale',
        message: RESTORE_STALE_MESSAGE,
      });
    });

    it('shows the API sentence when a new run is running, not a stale plan', () => {
      const error = failure(409, {
        title: 'Conflict',
        status: 409,
        code: 'Plans.RunInProgress',
        detail: 'Wait for the run.',
      });

      expect(classifyRestoreError(error)).toEqual({
        effect: 'failed',
        message: 'Wait for the run.',
      });
    });

    it('shows the sentence of a 400', () => {
      const error = failure(400, { title: 'Bad', status: 400, detail: 'Already current.' });

      expect(classifyRestoreError(error)).toEqual({
        effect: 'failed',
        message: 'Already current.',
      });
    });

    it('uses the general sentence for a 400 without detail and for other failures', () => {
      expect(classifyRestoreError(failure(400)).message).toBe(RESTORE_FAILED_MESSAGE);
      expect(classifyRestoreError(failure(500)).message).toBe(RESTORE_FAILED_MESSAGE);
      expect(classifyRestoreError(new Error('x')).message).toBe(RESTORE_FAILED_MESSAGE);
    });
  });

  describe('compareErrorMessageOf', () => {
    it('has its own sentence for comparing a version with itself', () => {
      const error = failure(400, { title: 'Bad', status: 400, code: 'Plans.CompareSameVersion' });

      expect(compareErrorMessageOf(error)).toBe(COMPARE_SAME_VERSION_MESSAGE);
    });

    it('uses the general sentence otherwise', () => {
      expect(compareErrorMessageOf(failure(400, { code: 'Other' }))).toBe(COMPARE_FAILED_MESSAGE);
      expect(compareErrorMessageOf(failure(500))).toBe(COMPARE_FAILED_MESSAGE);
      expect(compareErrorMessageOf(new Error('x'))).toBe(COMPARE_FAILED_MESSAGE);
    });
  });

  describe('isVersionMissing', () => {
    it('is true for 404 only', () => {
      expect(isVersionMissing(failure(404))).toBe(true);
      expect(isVersionMissing(failure(500))).toBe(false);
      expect(isVersionMissing(new Error('x'))).toBe(false);
    });
  });
});
