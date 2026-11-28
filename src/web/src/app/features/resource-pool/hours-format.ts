/**
 * Shows weekly hours in their shortest form: `40` for 40.00, `37.5` for 37.50, `37.25` as is.
 *
 * The API stores two decimals and may send `40.00`, which JSON parses to the number 40. Turning a
 * number into text with `String` adds no trailing zeros, rounds nothing, and always uses a dot,
 * unlike `toFixed` (fixed digits) or a locale formatter (could show "37,5"). It changes only the
 * text: the number the user types is the number that is sent.
 */
export function formatHours(hours: number): string {
  return String(hours);
}
