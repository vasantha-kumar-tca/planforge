import { formatCount } from './format-count';

describe('formatCount', () => {
  it.each([
    [0, '0 projects'],
    [1, '1 project'],
    [2, '2 projects'],
    [12, '12 projects'],
  ])('writes %s as "%s"', (count, expected) => {
    expect(formatCount(count, 'project', 'projects')).toBe(expected);
  });
});
