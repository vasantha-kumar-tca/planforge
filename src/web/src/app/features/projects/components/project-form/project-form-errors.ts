import { type ErrorSummaryItem } from '../../../../shared/ui/error-summary/error-summary';
import { type FieldErrors } from '../../data-access/project-errors';
import { type ProjectDraft } from '../../models/project.model';

// The `errors` keys the API sends (plan section 3.4).
export const NAME_KEY = 'name';
export const DURATION_KEY = 'durationWeeks';

const DURATION_NOT_A_NUMBER_MESSAGE =
  'Enter the duration as a whole number of weeks, for example 12.';

const WHOLE_NUMBER_PATTERN = /^\d+$/;

export function nameFieldIdOf(formId: string): string {
  return `${formId}-name`;
}

export function durationFieldIdOf(formId: string): string {
  return `${formId}-duration`;
}

/** The result of the only check the UI makes: can a request be built from what was typed? */
export type ShapeCheck =
  | { readonly valid: true; readonly draft: ProjectDraft }
  | { readonly valid: false; readonly errors: FieldErrors };

/**
 * Checks the shape of the draft, nothing else: the duration is digits only (or empty, which the
 * API reports as missing). Everything the domain decides (lengths, ranges) is the API's rule.
 */
export function checkFormShape(name: string, durationText: string): ShapeCheck {
  const trimmed = durationText.trim();
  if (trimmed === '') {
    return { valid: true, draft: { name, durationWeeks: null } };
  }
  if (!WHOLE_NUMBER_PATTERN.test(trimmed)) {
    return { valid: false, errors: { [DURATION_KEY]: [DURATION_NOT_A_NUMBER_MESSAGE] } };
  }
  return { valid: true, draft: { name, durationWeeks: Number(trimmed) } };
}

function targetIdOf(key: string, formId: string): string | null {
  if (key === NAME_KEY) {
    return nameFieldIdOf(formId);
  }
  return key === DURATION_KEY ? durationFieldIdOf(formId) : null;
}

/** One summary item per message: field messages link to their field, other messages stand alone. */
export function buildSummaryItems(
  errors: FieldErrors,
  formError: string | null,
  formId: string,
): ErrorSummaryItem[] {
  const items = Object.entries(errors).flatMap(([key, messages]) =>
    (messages ?? []).map((message) => ({ message, targetId: targetIdOf(key, formId) })),
  );
  return formError === null ? items : [...items, { message: formError, targetId: null }];
}
