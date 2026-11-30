const UNITS: readonly string[] = ['bytes', 'KB', 'MB', 'GB'];
const STEP = 1024;

/**
 * A byte count for people: binary units, one decimal, no ".0" for whole values, dot decimal.
 * 512 is "512 bytes", 18,740 is "18.3 KB", and 104,857,600 is "100 MB".
 */
export function formatSize(bytes: number): string {
  let value = bytes;
  let unit = 0;
  while (value >= STEP && unit < UNITS.length - 1) {
    value /= STEP;
    unit += 1;
  }
  const text =
    unit === 0 ? String(bytes) : (Math.round(value * 10) / 10).toFixed(1).replace(/\.0$/, '');
  return `${text} ${UNITS[unit] ?? 'bytes'}`;
}
