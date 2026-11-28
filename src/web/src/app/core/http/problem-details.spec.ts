import { HttpErrorResponse } from '@angular/common/http';
import {
  isProblemDetails,
  isValidationProblem,
  parseErrorKey,
  problemCodeFrom,
  problemFromError,
} from './problem-details';

const problem = { title: 'Bad Request', status: 400 };
const validationProblem = {
  ...problem,
  errors: { name: ['Enter a name.'], 'skills[1].name': ['Enter a skill name.'] },
};

describe('problem-details', () => {
  describe('isProblemDetails', () => {
    it('accepts a body with a title and a status', () => {
      expect(isProblemDetails({ ...problem, detail: 'Something', type: 'about:blank' })).toBe(true);
    });

    it.each([
      ['null', null],
      ['a string', 'oops'],
      ['no title', { status: 400 }],
      ['no status', { title: 'Bad Request' }],
      ['a numeric title', { title: 1, status: 400 }],
      ['a numeric detail', { ...problem, detail: 5 }],
    ])('rejects %s', (_name, body) => {
      expect(isProblemDetails(body)).toBe(false);
    });
  });

  describe('isValidationProblem', () => {
    it('accepts a problem whose errors map keys to string lists', () => {
      expect(isValidationProblem(validationProblem)).toBe(true);
    });

    it('rejects a problem without errors', () => {
      expect(isValidationProblem(problem)).toBe(false);
    });

    it('rejects errors whose values are not string lists', () => {
      expect(isValidationProblem({ ...problem, errors: { name: 'Enter a name.' } })).toBe(false);
    });
  });

  describe('problemFromError', () => {
    it('returns the validation problem from a 400 response', () => {
      const error = new HttpErrorResponse({ status: 400, error: validationProblem });

      expect(problemFromError(error)).toEqual(validationProblem);
    });

    it('returns a plain problem from a response without errors', () => {
      const error = new HttpErrorResponse({
        status: 404,
        error: { title: 'Not Found', status: 404 },
      });

      expect(problemFromError(error)).toEqual({ title: 'Not Found', status: 404 });
    });

    it('returns null when the body is not a problem', () => {
      const error = new HttpErrorResponse({ status: 502, error: '<html>Bad gateway</html>' });

      expect(problemFromError(error)).toBeNull();
    });

    it('returns null for an error that is not an HTTP response', () => {
      expect(problemFromError(new Error('network'))).toBeNull();
    });
  });

  describe('parseErrorKey', () => {
    it('reads a plain field key', () => {
      expect(parseErrorKey('weeklyCapacityHours')).toEqual({
        field: 'weeklyCapacityHours',
        index: null,
        property: null,
      });
    });

    it('reads an indexed key into field, 0-based index and property', () => {
      expect(parseErrorKey('skills[1].proficiency')).toEqual({
        field: 'skills',
        index: 1,
        property: 'proficiency',
      });
    });

    it.each(['', 'skills[1]', 'skills[x].name', 'skills[1].', '1name', 'a b'])(
      'returns null for the malformed key "%s"',
      (key) => {
        expect(parseErrorKey(key)).toBeNull();
      },
    );
  });

  describe('problemCodeFrom', () => {
    function failure(error: unknown): HttpErrorResponse {
      return new HttpErrorResponse({ status: 503, error });
    }

    it('reads the top-level code, where ASP.NET Core writes problem extensions', () => {
      expect(problemCodeFrom(failure({ ...problem, code: 'SkillAliases.NotSuggested' }))).toBe(
        'SkillAliases.NotSuggested',
      );
    });

    it.each([
      ['a network failure', new HttpErrorResponse({ status: 0 })],
      ['a body without a code', failure(problem)],
      ['a code nested under extensions', failure({ ...problem, extensions: { code: 'X.Y' } })],
      ['a numeric code', failure({ ...problem, code: 5 })],
      ['a string body', failure('oops')],
      ['a non-HTTP error', new Error('boom')],
    ])('returns null for %s', (_name, error) => {
      expect(problemCodeFrom(error)).toBeNull();
    });
  });
});
