import { parseErrorKey } from '../../../../core/http/problem-details';
import { type ErrorSummaryItem } from '../../../../shared/ui/error-summary/error-summary';
import { type FieldErrors } from '../../data-access/models/field-errors.model';
import { type MemberSkill } from '../../data-access/models/team-member.model';
import {
  type SkillRowDraft,
  type SkillRowErrors,
  type SkillRowProperty,
  skillAddButtonId,
  skillFieldId,
} from '../skill-rows-editor/skill-rows-editor.component';

// The `errors` keys the API sends (plan section 3.4).
export const NAME_KEY = 'name';
export const TEAM_KEY = 'teamId';
export const HOURS_KEY = 'weeklyCapacityHours';
export const SKILLS_KEY = 'skills';
export const YEARS_KEY = 'yearsOfExperience';

const HOURS_EMPTY_MESSAGE = 'Enter the weekly capacity in hours.';
const HOURS_NOT_A_NUMBER_MESSAGE = 'Enter the weekly capacity as a number, for example 37.5.';
const YEARS_NOT_WHOLE_MESSAGE = 'Enter whole years, for example 5.';
const PROFICIENCY_NOT_CHOSEN_MESSAGE = 'Choose a proficiency.';

// Digits with an optional dot (and an optional minus, so the API can report a negative). This only
// decides whether a number can be built; the range and the decimals are the API's rules.
const NUMBER_PATTERN = /^-?(\d+\.?\d*|\.\d+)$/;

// Whole years, with an optional minus for the same reason: "-1" is the API's to reject.
const WHOLE_NUMBER_PATTERN = /^-?\d+$/;

/** The `errors` key of a skill row field, for example `skills[1].name` for row 2's name. */
export function skillErrorKey(index: number, property: SkillRowProperty): string {
  return `${SKILLS_KEY}[${String(index)}].${property}`;
}

/** True for `skills[i].name` and `skills[i].proficiency`, the keys that depend on row positions. */
export function isSkillRowKey(key: string): boolean {
  const parsed = parseErrorKey(key);
  return parsed?.field === SKILLS_KEY && parsed.index !== null;
}

/** The result of the only checks the UI makes: can a request be built from what was typed? */
export type ShapeCheck =
  | {
      readonly valid: true;
      readonly hours: number;
      readonly yearsOfExperience: number | null;
      readonly skills: MemberSkill[];
    }
  | { readonly valid: false; readonly errors: FieldErrors };

/**
 * Checks the shape of the draft, nothing else: the hours are a number, every row has a
 * proficiency, and any years typed are a whole number (blank is fine: not recorded). Everything the domain decides (ranges, lengths, duplicates) is left to the API.
 */
export function checkFormShape(
  hoursText: string,
  yearsText: string,
  rows: readonly SkillRowDraft[],
): ShapeCheck {
  const errors: Record<string, string[]> = {};
  const hours = parseHours(hoursText);
  if (hours === null) {
    errors[HOURS_KEY] = [
      hoursText.trim() === '' ? HOURS_EMPTY_MESSAGE : HOURS_NOT_A_NUMBER_MESSAGE,
    ];
  }
  const totalYears = parseYears(yearsText);
  if (totalYears === NOT_WHOLE) {
    errors[YEARS_KEY] = [YEARS_NOT_WHOLE_MESSAGE];
  }
  const skills: MemberSkill[] = [];
  rows.forEach((row, index) => {
    const years = parseYears(row.years);
    if (years === NOT_WHOLE) {
      errors[skillErrorKey(index, YEARS_KEY)] = [YEARS_NOT_WHOLE_MESSAGE];
    }
    if (row.proficiency === null) {
      errors[skillErrorKey(index, 'proficiency')] = [PROFICIENCY_NOT_CHOSEN_MESSAGE];
    } else if (years !== NOT_WHOLE) {
      skills.push({ name: row.name, proficiency: row.proficiency, yearsOfExperience: years });
    }
  });
  if (hours === null || totalYears === NOT_WHOLE || Object.keys(errors).length > 0) {
    return { valid: false, errors };
  }
  return { valid: true, hours, yearsOfExperience: totalYears, skills };
}

const NOT_WHOLE = Symbol('not-whole');

/** Blank means not recorded (`null`); anything else must be a whole number. */
function parseYears(text: string): number | null | typeof NOT_WHOLE {
  const trimmed = text.trim();
  if (trimmed === '') {
    return null;
  }
  return WHOLE_NUMBER_PATTERN.test(trimmed) ? Number(trimmed) : NOT_WHOLE;
}

function parseHours(text: string): number | null {
  const trimmed = text.trim();
  return NUMBER_PATTERN.test(trimmed) ? Number(trimmed) : null;
}

/** Sorts the messages of every skill row into one entry per row, by position. */
export function rowErrorsOf(errors: FieldErrors, rowCount: number): SkillRowErrors[] {
  return Array.from({ length: rowCount }, (_, index) => ({
    name: errors[skillErrorKey(index, 'name')] ?? [],
    proficiency: errors[skillErrorKey(index, 'proficiency')] ?? [],
    yearsOfExperience: errors[skillErrorKey(index, YEARS_KEY)] ?? [],
  }));
}

/** Ids of the form's own fields, so the summary can move focus to them. */
export function nameFieldIdOf(formId: string): string {
  return `${formId}-name`;
}

export function teamFieldIdOf(formId: string): string {
  return `${formId}-team`;
}

export function hoursFieldIdOf(formId: string): string {
  return `${formId}-hours`;
}

export function yearsFieldIdOf(formId: string): string {
  return `${formId}-years`;
}

/**
 * One summary item per message, in the form's order: Name, hours, the Skills group, each row,
 * then anything the form has no field for (plain text), then the form-level message.
 */
export function buildSummaryItems(
  errors: FieldErrors,
  rowCount: number,
  formError: string | null,
  formId: string,
): ErrorSummaryItem[] {
  const items: ErrorSummaryItem[] = [
    ...itemsFor(errors[NAME_KEY], nameFieldIdOf(formId)),
    ...itemsFor(errors[TEAM_KEY], teamFieldIdOf(formId)),
    ...itemsFor(errors[HOURS_KEY], hoursFieldIdOf(formId)),
    ...itemsFor(errors[YEARS_KEY], yearsFieldIdOf(formId)),
    ...itemsFor(errors[SKILLS_KEY], skillAddButtonId(formId)),
  ];
  for (let index = 0; index < rowCount; index += 1) {
    const prefix = `Skill ${String(index + 1)}: `;
    for (const property of ['name', 'proficiency', YEARS_KEY] as const) {
      items.push(
        ...itemsFor(
          errors[skillErrorKey(index, property)],
          skillFieldId(formId, index, property),
          prefix,
        ),
      );
    }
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
  const keys = new Set([NAME_KEY, TEAM_KEY, HOURS_KEY, YEARS_KEY, SKILLS_KEY]);
  for (let index = 0; index < rowCount; index += 1) {
    keys.add(skillErrorKey(index, 'name'));
    keys.add(skillErrorKey(index, 'proficiency'));
    keys.add(skillErrorKey(index, YEARS_KEY));
  }
  return keys;
}
