import { HttpErrorResponse } from '@angular/common/http';
import {
  classifyPlanWriteError,
  commentaryUnavailableReasonOf,
  isCommentaryVersionGone,
  isRiskReviewVersionGone,
  risksUnavailableReasonOf,
} from './plan-errors';
import { APPLY_UNAVAILABLE_MESSAGE, PIN_CONFLICT_MESSAGE } from './plan-messages';

function problem(
  status: number,
  code?: string,
  errors?: Record<string, string[]>,
): HttpErrorResponse {
  return new HttpErrorResponse({ status, error: { title: 'x', status, code, errors } });
}

describe('plan errors', () => {
  describe('classifyPlanWriteError', () => {
    it('shows the first validation message of a 400 for the pin', () => {
      const failure = classifyPlanWriteError(
        problem(400, undefined, { memberId: ['Not in the pool.'] }),
        'pin',
      );

      expect(failure).toMatchObject({ effect: 'invalid', message: 'Not in the pool.' });
    });

    it('reloads on an unknown task', () => {
      expect(classifyPlanWriteError(problem(400, 'Plans.UnknownTask'), 'pin').effect).toBe(
        'reload',
      );
    });

    it('reloads with the words of the write on a stale version', () => {
      expect(classifyPlanWriteError(problem(409, 'Plans.VersionStale'), 'pin')).toMatchObject({
        effect: 'reload',
        message: PIN_CONFLICT_MESSAGE,
      });
    });

    it('reloads when the suggestion is gone', () => {
      expect(
        classifyPlanWriteError(problem(404, 'Plans.SuggestionNotFound'), 'apply'),
      ).toMatchObject({ effect: 'reload', message: APPLY_UNAVAILABLE_MESSAGE });
    });

    it('reloads when the version is gone', () => {
      expect(classifyPlanWriteError(problem(404, 'Plans.VersionNotFound'), 'unpin').effect).toBe(
        'reload',
      );
    });

    it('says the project is gone for any other 404', () => {
      expect(classifyPlanWriteError(problem(404, 'Projects.NotFound'), 'pin').effect).toBe('gone');
    });

    it('says failed for a server error or a network failure', () => {
      expect(classifyPlanWriteError(problem(500), 'apply').effect).toBe('failed');
      expect(classifyPlanWriteError(new Error('offline'), 'pin').effect).toBe('failed');
    });
  });

  describe('commentary failures', () => {
    it('is not configured only for the 503 of an unset model', () => {
      expect(commentaryUnavailableReasonOf(problem(503, 'Plans.CommentaryLlmNotConfigured'))).toBe(
        'NotConfigured',
      );
    });

    it.each([
      ['unavailable', problem(503, 'Plans.CommentaryLlmUnavailable')],
      ['invalid', problem(503, 'Plans.CommentaryInvalid')],
      ['a network failure', new Error('offline')],
    ])('is failed when it is %s', (_name, error) => {
      expect(commentaryUnavailableReasonOf(error)).toBe('Failed');
    });

    it('knows a 404 means the version is gone', () => {
      expect(isCommentaryVersionGone(problem(404))).toBe(true);
      expect(isCommentaryVersionGone(problem(503))).toBe(false);
    });
  });

  describe('risk review failures', () => {
    it('is not configured only for the 503 of an unset model', () => {
      expect(risksUnavailableReasonOf(problem(503, 'Plans.RiskReviewLlmNotConfigured'))).toBe(
        'NotConfigured',
      );
    });

    it.each([
      ['invalid', problem(503, 'Plans.RiskReviewInvalid')],
      ['a network failure', new Error('offline')],
    ])('is failed when it is %s', (_name, error) => {
      expect(risksUnavailableReasonOf(error)).toBe('Failed');
    });

    it('knows a 404 means the version is gone', () => {
      expect(isRiskReviewVersionGone(problem(404))).toBe(true);
      expect(isRiskReviewVersionGone(problem(503))).toBe(false);
    });
  });
});
