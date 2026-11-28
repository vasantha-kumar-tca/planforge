/**
 * Messages per field, keyed exactly as the API's `errors` object: `name`, `weeklyCapacityHours`,
 * `skills`, `skills[1].name`, `skills[1].proficiency` (plan section 3.4).
 */
export type FieldErrors = Readonly<Partial<Record<string, readonly string[]>>>;
