import { numberFieldChars, parseNumberText, stepNumber } from './number-step';

const hours = { min: 1, max: 60, step: 1 };

describe('parseNumberText', () => {
  it.each([
    ['12', 12],
    ['37.5', 37.5],
    ['.5', 0.5],
    ['40.', 40],
    [' 8 ', 8],
  ])('reads "%s" as %s', (text, expected) => {
    expect(parseNumberText(text)).toBe(expected);
  });

  it.each(['', '   ', 'abc', '1,5', '-3', '1e3', '1 2', '.'])('rejects "%s"', (text) => {
    expect(parseNumberText(text)).toBeNull();
  });
});

describe('stepNumber', () => {
  it('adds and subtracts the step', () => {
    expect(stepNumber('40', 'up', hours)).toBe('41');
    expect(stepNumber('40', 'down', hours)).toBe('39');
  });

  it('keeps the fraction instead of snapping', () => {
    expect(stepNumber('37.5', 'up', hours)).toBe('38.5');
    expect(stepNumber('37.5', 'down', hours)).toBe('36.5');
  });

  it('rounds away binary floating point noise', () => {
    expect(stepNumber('0.2', 'up', { min: null, max: null, step: 0.1 })).toBe('0.3');
    expect(stepNumber('0.3', 'down', { min: null, max: null, step: 0.1 })).toBe('0.2');
  });

  it('clamps at the minimum and the maximum', () => {
    expect(stepNumber('1', 'down', hours)).toBe('1');
    expect(stepNumber('60', 'up', hours)).toBe('60');
    expect(stepNumber('1.5', 'down', hours)).toBe('1');
    expect(stepNumber('59.5', 'up', hours)).toBe('60');
  });

  it('goes to the maximum from above it, and to the minimum from below it', () => {
    expect(stepNumber('90', 'down', hours)).toBe('60');
    expect(stepNumber('0.2', 'up', hours)).toBe('1');
  });

  it('goes to the nearest limit when stepping further out of range', () => {
    expect(stepNumber('0.2', 'down', hours)).toBe('1');
    expect(stepNumber('90', 'up', hours)).toBe('60');
  });

  it('steps without limits when none are given', () => {
    expect(stepNumber('5', 'down', { min: null, max: null, step: 1 })).toBe('4');
  });

  it.each(['', '  ', 'abc', '1,5'])('treats "%s" as empty and fills the minimum', (text) => {
    expect(stepNumber(text, 'up', hours)).toBe('1');
    expect(stepNumber(text, 'down', hours)).toBe('1');
  });

  it('fills the step when there is no minimum', () => {
    expect(stepNumber('', 'up', { min: null, max: 10, step: 2 })).toBe('2');
  });
});

describe('numberFieldChars', () => {
  it.each([
    [60, 2, 5],
    [104, 0, 3],
    [400, 2, 6],
    [9, 0, 1],
  ])('sizes max %s with %s fraction digits to %s characters', (max, digits, expected) => {
    expect(numberFieldChars(max, digits)).toBe(expected);
  });
});
