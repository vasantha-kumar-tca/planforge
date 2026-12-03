/** What the user typed for an estimate: the hours to send, or the message to show. */
export type EstimateInput =
  | { readonly hours: number; readonly error: null }
  | { readonly hours: null; readonly error: string };

export const ESTIMATE_NOT_A_NUMBER = 'Enter a number of hours.';

const PLAIN_DECIMAL = /^(\d+\.?\d*|\.\d+)$/;

/**
 * The only check before sending: the text is a number, so NaN never reaches the API. Whether it is
 * above 0, within `policy.maxTaskHours` or has too many decimals is the API's call; its 400 message
 * is shown under the field.
 */
export function parseEstimateInput(text: string): EstimateInput {
  const trimmed = text.trim();
  if (!PLAIN_DECIMAL.test(trimmed)) {
    return { hours: null, error: ESTIMATE_NOT_A_NUMBER };
  }
  return { hours: Number(trimmed), error: null };
}
