import { type ErrorSummaryItem } from '../../../../shared/ui/error-summary/error-summary';
import { type FieldErrors } from '../../data-access/models/field-errors.model';

// The `errors` keys the API sends for an alias group (plan skill-aliases, section 3).
export const CANONICAL_NAME_KEY = 'canonicalName';
export const ALIASES_KEY = 'aliases';

const ALIAS_ROW_KEY_PATTERN = /^aliases\[\d+\]$/;

/** The `errors` key of one alias row (0-based), for example `aliases[1]` for row 2. */
export function aliasErrorKey(index: number): string {
  return `${ALIASES_KEY}[${String(index)}]`;
}

/** True for `aliases[i]`, the keys that depend on row positions. */
export function isAliasRowKey(key: string): boolean {
  return ALIAS_ROW_KEY_PATTERN.test(key);
}

/** Ids of the form's fields, so the summary can move focus to them. */
export function canonicalNameFieldIdOf(formId: string): string {
  return `${formId}-name`;
}

export function aliasFieldIdOf(formId: string, index: number): string {
  return `${formId}-alias-${String(index + 1)}`;
}

export function aliasAddButtonIdOf(formId: string): string {
  return `${formId}-alias-add`;
}

/** Sorts the messages of every alias row into one entry per row, by position. */
export function rowErrorsOf(errors: FieldErrors, rowCount: number): (readonly string[])[] {
  return Array.from({ length: rowCount }, (_, index) => errors[aliasErrorKey(index)] ?? []);
}

/**
 * One summary item per message, in the form's order: main name, the aliases group, each row, then
 * anything the form has no field for (plain text), then the form-level message (a 409 or a failed
 * request, plain text).
 */
export function buildSummaryItems(
  errors: FieldErrors,
  rowCount: number,
  formError: string | null,
  formId: string,
): ErrorSummaryItem[] {
  const items: ErrorSummaryItem[] = [
    ...itemsFor(errors[CANONICAL_NAME_KEY], canonicalNameFieldIdOf(formId)),
    ...itemsFor(errors[ALIASES_KEY], aliasAddButtonIdOf(formId)),
  ];
  for (let index = 0; index < rowCount; index += 1) {
    items.push(
      ...itemsFor(
        errors[aliasErrorKey(index)],
        aliasFieldIdOf(formId, index),
        `Alias ${String(index + 1)}: `,
      ),
    );
  }
  const known = knownKeys(rowCount);
  for (const [key, messages] of Object.entries(errors)) {
    if (!known.has(key)) {
      items.push(...itemsFor(messages, null));
    }
  }
  return formError === null ? items : [...items, { message: formError, targetId: null }];
}

function itemsFor(
  messages: readonly string[] | undefined,
  targetId: string | null,
  prefix = '',
): ErrorSummaryItem[] {
  return (messages ?? []).map((message) => ({ message: `${prefix}${message}`, targetId }));
}

function knownKeys(rowCount: number): ReadonlySet<string> {
  const keys = new Set([CANONICAL_NAME_KEY, ALIASES_KEY]);
  for (let index = 0; index < rowCount; index += 1) {
    keys.add(aliasErrorKey(index));
  }
  return keys;
}
