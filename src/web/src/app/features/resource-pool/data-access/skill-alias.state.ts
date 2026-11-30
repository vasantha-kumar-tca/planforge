import { type PoolSkill, type SkillAliasGroup } from '../models/skill-alias.model';
import { type FieldErrors } from './models/field-errors.model';
import { type LoadStatus } from './resource-pool-outcomes';
import { type SuggestionAction } from './skill-alias-errors';
import { type SuggestFailure } from './skill-alias-messages';

/** What happened to Confirm or Reject on a suggestion card: the page moves focus for each. */
export type SuggestionActionOutcome = 'done' | 'alreadyHandled' | 'failed';

/** The card whose Confirm or Reject is in flight. */
export interface BusySuggestion {
  readonly groupId: string;
  readonly action: SuggestionAction;
}

export interface SkillAliasState {
  readonly skills: readonly PoolSkill[];
  readonly groups: readonly SkillAliasGroup[];
  readonly loadStatus: LoadStatus;
  readonly isSuggesting: boolean;
  readonly suggestFailure: SuggestFailure | null;
  readonly busySuggestion: BusySuggestion | null;
  readonly suggestionErrors: Readonly<Record<string, string>>;
  readonly isSaving: boolean;
  readonly fieldErrors: FieldErrors;
  readonly formError: string | null;
  readonly isGroupGone: boolean;
  readonly isDeleting: boolean;
  readonly deleteError: string | null;
  readonly lastChangedGroupId: string | null;
}

export const INITIAL_SKILL_ALIAS_STATE: SkillAliasState = {
  skills: [],
  groups: [],
  loadStatus: 'idle',
  isSuggesting: false,
  suggestFailure: null,
  busySuggestion: null,
  suggestionErrors: {},
  isSaving: false,
  fieldErrors: {},
  formError: null,
  isGroupGone: false,
  isDeleting: false,
  deleteError: null,
  lastChangedGroupId: null,
};
