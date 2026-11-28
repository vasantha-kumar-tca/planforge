import { formatHours } from './hours-format';

describe('formatHours', () => {
  it.each([
    [40, '40'],
    [37.5, '37.5'],
    [37.25, '37.25'],
    [0, '0'],
  ])('shows %s as "%s"', (hours, expected) => {
    expect(formatHours(hours)).toBe(expected);
  });

  it('shows the API values 40.00 and 37.50 without trailing zeros (JSON turns them into 40 and 37.5)', () => {
    expect([40.0, 37.5].map(formatHours)).toEqual(['40', '37.5']);
  });

  it('never rounds, so a value the API would reject is shown as it is', () => {
    expect(formatHours(37.125)).toBe('37.125');
  });

  it('uses a dot as the decimal separator whatever the browser locale', () => {
    const toLocaleString = vi.spyOn(Number.prototype, 'toLocaleString').mockReturnValue('37,5');

    expect(formatHours(37.5)).toBe('37.5');

    toLocaleString.mockRestore();
  });
});
