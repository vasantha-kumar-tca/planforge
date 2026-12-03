import { parseEstimateInput } from './estimate-input';

describe('parseEstimateInput', () => {
  it.each(['24', ' 24 ', '24.5', '0.25', '.5', '8.'])('accepts %j', (text) => {
    expect(parseEstimateInput(text).error).toBeNull();
  });

  it('returns the number', () => {
    expect(parseEstimateInput(' 12.25 ').hours).toBe(12.25);
  });

  it.each(['', '  ', 'abc', '1e3', '-5', '1,5', 'NaN', '.'])(
    'rejects %j as not a number',
    (text) => {
      expect(parseEstimateInput(text).error).toBe('Enter a number of hours.');
    },
  );

  it.each(['0', '0.0', '1.234'])('leaves %j to the API', (text) => {
    expect(parseEstimateInput(text).error).toBeNull();
  });
});
