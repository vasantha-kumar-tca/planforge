import { formatSize } from './format-size';

describe('formatSize', () => {
  it.each([
    [0, '0 bytes'],
    [512, '512 bytes'],
    [1024, '1 KB'],
    [18_740, '18.3 KB'],
    [2_516_582, '2.4 MB'],
    [104_857_600, '100 MB'],
    [1_073_741_824, '1 GB'],
  ])('writes %d bytes as "%s"', (bytes, expected) => {
    expect(formatSize(bytes)).toBe(expected);
  });
});
