import { HttpErrorResponse } from '@angular/common/http';

/** RFC 7807 problem the API returns for a failed request (shape: plan section 3.6). */
export interface ProblemDetails {
  type?: string;
  title: string;
  status: number;
  detail?: string;
}

/** A 400 problem whose `errors` map keys such as `name` or `skills[1].name` to messages. */
export interface ValidationProblem extends ProblemDetails {
  errors: Record<string, string[]>;
}

/**
 * An `errors` key split into its parts: `name` has no index or property, `skills[1].name` is
 * field `skills`, index 1 (0-based, as the API counts), property `name`.
 */
export interface ErrorKey {
  field: string;
  index: number | null;
  property: string | null;
}

const ERROR_KEY_PATTERN = /^(?<field>[A-Za-z]\w*)(?:\[(?<index>\d+)\]\.(?<property>[A-Za-z]\w*))?$/;

function isObject(value: unknown): value is object {
  return typeof value === 'object' && value !== null;
}

function isStringArray(value: unknown): value is string[] {
  return Array.isArray(value) && value.every((item) => typeof item === 'string');
}

export function isProblemDetails(body: unknown): body is ProblemDetails {
  return (
    isObject(body) &&
    'title' in body &&
    typeof body.title === 'string' &&
    'status' in body &&
    typeof body.status === 'number' &&
    (!('detail' in body) || body.detail === undefined || typeof body.detail === 'string')
  );
}

export function isValidationProblem(body: unknown): body is ValidationProblem {
  return (
    isProblemDetails(body) &&
    'errors' in body &&
    isObject(body.errors) &&
    Object.values(body.errors).every(isStringArray)
  );
}

/**
 * Narrows what a failed request threw to the API's problem body.
 * Returns null for anything else (network failure, a non-problem body, a non-HTTP error).
 */
export function problemFromError(error: unknown): ProblemDetails | ValidationProblem | null {
  if (!(error instanceof HttpErrorResponse)) {
    return null;
  }
  const body: unknown = error.error;
  if (isValidationProblem(body)) {
    return body;
  }
  return isProblemDetails(body) ? body : null;
}

/** Splits an `errors` key; returns null when the key is not in the API's camelCase key format. */
export function parseErrorKey(key: string): ErrorKey | null {
  const match = ERROR_KEY_PATTERN.exec(key);
  if (match === null) {
    return null;
  }
  // Groups of an optional part are undefined at run time, which the built-in type does not say.
  const parts: Partial<Record<string, string>> = match.groups ?? {};
  const { field, index, property } = parts;
  if (field === undefined) {
    return null;
  }
  return {
    field,
    index: index === undefined ? null : Number(index),
    property: property ?? null,
  };
}

/**
 * The machine-readable `code` of a problem (for example `SkillAliases.LlmNotConfigured`), or null.
 * ASP.NET Core writes problem extensions as top-level JSON properties, so only that path is read.
 */
export function problemCodeFrom(error: unknown): string | null {
  if (!(error instanceof HttpErrorResponse)) {
    return null;
  }
  const body: unknown = error.error;
  return isObject(body) && 'code' in body && typeof body.code === 'string' ? body.code : null;
}
