import { describedByOf, errorIdOf, hintIdOf } from './field-shell';

describe('field ids', () => {
  it('derives the hint and error ids from the field id', () => {
    expect(hintIdOf('name')).toBe('name-hint');
    expect(errorIdOf('name')).toBe('name-error');
  });

  it.each([
    [false, false, null],
    [true, false, 'name-hint'],
    [false, true, 'name-error'],
    [true, true, 'name-hint name-error'],
  ])('describedByOf(hint %s, errors %s) is %s', (hasHint, hasErrors, expected) => {
    expect(describedByOf('name', hasHint, hasErrors)).toBe(expected);
  });
});
