/** The limits and increment a number field steps within. `null` means "no limit". */
export interface NumberStepOptions {
  readonly min: number | null;
  readonly max: number | null;
  readonly step: number;
}

export type StepDirection = 'up' | 'down';

/** Plain dot decimals only: "12", "37.5", ".5", "40.". No sign, exponent, comma or separator. */
const PLAIN_DECIMAL = /^(\d+\.?\d*|\.\d+)$/;

/** The number a text field holds, or `null` when the text is empty or not a plain number. */
export function parseNumberText(text: string): number | null {
  const trimmed = text.trim();
  return PLAIN_DECIMAL.test(trimmed) ? Number(trimmed) : null;
}

/**
 * The text after one step up or down. A value outside the limits goes to the nearest limit in
 * either direction (0.2 steps to `min`, 90 steps to `max`). Inside the limits the fraction is kept
 * (37.5 + 1 = 38.5), the result is clamped to `min` and `max`, and rounded to the larger decimal
 * count of the text and the step so binary floating point never shows (0.1 + 0.2 is 0.3). Empty
 * or non-numeric text steps to `min`, or to `step` when there is no `min`. This is display behaviour; the API judges every value.
 */
export function stepNumber(
  text: string,
  direction: StepDirection,
  options: NumberStepOptions,
): string {
  const current = parseNumberText(text);
  if (current === null) {
    return String(options.min ?? options.step);
  }
  if (options.min !== null && current < options.min) {
    return String(options.min);
  }
  if (options.max !== null && current > options.max) {
    return String(options.max);
  }
  const signedStep = direction === 'up' ? options.step : -options.step;
  const places = Math.max(decimalPlaces(text.trim()), decimalPlaces(String(options.step)));
  const stepped = Number((current + signedStep).toFixed(places));
  return String(clamp(stepped, options));
}

/** How many characters the widest value takes: the integer digits of `max`, plus the fraction. */
export function numberFieldChars(max: number, fractionDigits: number): number {
  const integerDigits = String(Math.trunc(max)).length;
  return fractionDigits > 0 ? integerDigits + 1 + fractionDigits : integerDigits;
}

function clamp(value: number, { min, max }: NumberStepOptions): number {
  const atLeastMin = min === null ? value : Math.max(value, min);
  return max === null ? atLeastMin : Math.min(atLeastMin, max);
}

function decimalPlaces(text: string): number {
  const dot = text.indexOf('.');
  return dot < 0 ? 0 : text.length - dot - 1;
}
