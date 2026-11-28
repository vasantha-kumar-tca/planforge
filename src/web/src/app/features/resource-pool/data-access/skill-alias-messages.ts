// The words the store shows after an alias action. They follow docs/ux/resource-pool.md section 8.
// Messages that name skills in a conflict come from the API (ProblemDetails `detail`), not from here.

import { type SkillAliasSuggestionsResponse } from '../models/skill-alias.model';

/** The top-level `code` values the API sends for alias problems (plan section 3). */
export const SKILL_ALIAS_CODES = {
  notSuggested: 'SkillAliases.NotSuggested',
  llmNotConfigured: 'SkillAliases.LlmNotConfigured',
  llmUnavailable: 'SkillAliases.LlmUnavailable',
  invalidModelResponse: 'SkillAliases.InvalidModelResponse',
} as const;

/** Why "Suggest aliases" gave nothing; the page turns it into an alert. */
export type SuggestFailure = 'notConfigured' | 'unavailable' | 'invalidResponse' | 'unreachable';

export interface SuggestAlertCopy {
  readonly heading: string;
  readonly message: string;
  /** What the alert's button does: ask again, or open the create form. */
  readonly action: 'retry' | 'create';
}

const NO_SUGGESTIONS_HEADING = 'No suggestions this time';

export const SUGGEST_ALERTS: Readonly<Record<SuggestFailure, SuggestAlertCopy>> = {
  notConfigured: {
    heading: 'Suggestions are not available',
    message:
      'Suggestions need an AI model, and none is configured. You can still create groups by hand.',
    action: 'create',
  },
  unavailable: {
    heading: NO_SUGGESTIONS_HEADING,
    message: 'The AI model did not respond. Try again later.',
    action: 'retry',
  },
  invalidResponse: {
    heading: NO_SUGGESTIONS_HEADING,
    message: 'The AI model gave an answer that could not be used. Try again.',
    action: 'retry',
  },
  unreachable: {
    heading: NO_SUGGESTIONS_HEADING,
    message: 'The ReqMapper API did not respond. Check that it is running, then try again.',
    action: 'retry',
  },
};

export const ALIAS_SAVE_FAILED_MESSAGE =
  'Could not save the alias group. Your changes are still here; try Save again. If it keeps failing, check that the ReqMapper API is running.';

export const ALREADY_HANDLED_MESSAGE =
  'This suggestion was already handled. The list is up to date.';

export const GROUP_GONE_MESSAGE = 'This alias group no longer exists.';

/** The accessible name of a suggestion card's busy button, which shows only "Confirming…". */
export function confirmingLabel(name: string): string {
  return `Confirming alias group ${name}`;
}

/** The accessible name of a suggestion card's busy button, which shows only "Rejecting…". */
export function rejectingLabel(name: string): string {
  return `Rejecting alias group ${name}`;
}

export function confirmedMessage(name: string): string {
  return `Confirmed the alias group ${name}. Skill counts are updated.`;
}

export function rejectedMessage(name: string): string {
  return `Rejected the suggestion ${name}. It will not be suggested again.`;
}

export function createdAliasGroupMessage(name: string): string {
  return `Created the alias group ${name}. Skill counts are updated.`;
}

export function editedSuggestionMessage(name: string): string {
  return `Saved changes to the suggestion ${name}.`;
}

export function editedAliasGroupMessage(name: string): string {
  return `Saved changes to the alias group ${name}. Skill counts are updated.`;
}

export function deletedAliasGroupMessage(name: string): string {
  return `Deleted the alias group ${name}. Its skills are counted separately again.`;
}

export function aliasGroupAlreadyDeletedMessage(name: string): string {
  return `The alias group ${name} was already deleted.`;
}

export function confirmFailedMessage(name: string): string {
  return `Could not confirm the suggestion ${name}. Try again.`;
}

export function rejectFailedMessage(name: string): string {
  return `Could not reject the suggestion ${name}. Try again.`;
}

export function aliasDeleteFailedMessage(name: string): string {
  return `Could not delete the alias group ${name}. Try again.`;
}

function plural(count: number, one: string, many: string): string {
  return count === 1 ? one : many;
}

function suggestedPart(created: number): string {
  return created === 1
    ? 'The assistant suggested 1 alias group. Review it under Alias suggestions to review.'
    : `The assistant suggested ${String(created)} alias groups. Review them under Alias suggestions to review.`;
}

function noneSuggestedPart(considered: number): string {
  if (considered === 0) {
    return 'No new suggestions. Every skill is already in a confirmed group or waiting for your review.';
  }
  return `No new suggestions for the ${String(considered)} ${plural(considered, 'skill', 'skills')} not yet in a group.`;
}

function leftOutPart(discarded: number): string {
  if (discarded === 0) {
    return '';
  }
  return discarded === 1
    ? ' 1 suggestion was left out because it repeated or overlapped an existing group.'
    : ` ${String(discarded)} suggestions were left out because they repeated or overlapped existing groups.`;
}

/** The status line after "Suggest aliases" answered 200. */
export function suggestionsMessage(response: SkillAliasSuggestionsResponse): string {
  const created = response.createdGroups.length;
  const main =
    created > 0 ? suggestedPart(created) : noneSuggestedPart(response.consideredSkillCount);
  return `${main}${leftOutPart(response.discardedGroupCount)}`;
}

/** "C#", "C# and ASP.NET Core", "A, B and C": the delete dialog's list of names. */
export function joinWithAnd(names: readonly string[]): string {
  const last = names.at(-1);
  if (last === undefined) {
    return '';
  }
  if (names.length === 1) {
    return last;
  }
  return `${names.slice(0, -1).join(', ')} and ${last}`;
}
