import { formatCount } from '../../../shared/format/format-count';
import { type PlanVersion } from '../models/plan.model';
import { PLANNING_LOAD_FAILED_MESSAGE } from './planning-messages';

// The words the plan store shows the user. They follow docs/ux/planning-run.md, section 5.8.

export const PLAN_LOADING_LABEL = 'Loading the plan…';
export const CHARTS_LOADING_LABEL = 'Loading the charts…';
export const PLAN_LOAD_FAILED_HEADING = 'Could not load the plan';
export const PLAN_MISSING_HEADING = 'The plan could not be found.';
export const PLAN_MISSING_MESSAGE = 'Try again, or start planning again from Requirements.';

/** What the Plan tab page shows while the plan loads, fails to load, or is missing. */
export const PLAN_PAGE_MESSAGES = {
  loading: PLAN_LOADING_LABEL,
  chartsLoading: CHARTS_LOADING_LABEL,
  failedHeading: PLAN_LOAD_FAILED_HEADING,
  failedMessage: PLANNING_LOAD_FAILED_MESSAGE,
  missingHeading: PLAN_MISSING_HEADING,
  missingMessage: PLAN_MISSING_MESSAGE,
} as const;

export const ESTIMATE_CONFLICT_MESSAGE =
  'The plan changed while you were editing. Your change was not saved. The latest version is shown.';
export const ESTIMATE_UNKNOWN_TASK_MESSAGE =
  'This task is no longer in the plan. The latest plan is shown.';
export const ESTIMATE_PROJECT_GONE_MESSAGE =
  'This project no longer exists. Your change was not saved.';
export const ESTIMATE_SAVE_FAILED_MESSAGE =
  'Could not save the estimate. Your value is still here. Try again.';
export const ESTIMATE_INVALID_MESSAGE = 'Enter a valid number of hours.';

export const PIN_CONFLICT_MESSAGE =
  'The plan changed before your pin was saved. Nothing was changed. The latest version is shown.';
export const PIN_INVALID_MESSAGE = 'The pin could not be saved.';
export const PIN_SAVE_FAILED_MESSAGE = 'Could not save the pin. Try again.';
export const UNPIN_FAILED_MESSAGE = 'Could not unpin the task. Try again.';

export const APPLY_CONFLICT_MESSAGE =
  'The plan changed before the suggestion was applied. Nothing was changed. The latest version is shown.';
export const APPLY_UNAVAILABLE_MESSAGE =
  'This suggestion is no longer available. The latest plan is shown.';
export const APPLY_FAILED_MESSAGE = 'Could not apply the suggestion. Try again.';

export const COMMENTARY_UNAVAILABLE_ANNOUNCEMENT =
  'Explanations and suggestions are unavailable. The plan is unchanged.';

export const RISKS_WRITING_ANNOUNCEMENT = 'Writing explanations…';
export const RISKS_UNAVAILABLE_ANNOUNCEMENT =
  'Explanations for gaps and risks are unavailable. The findings are unchanged.';
export const RISKS_READY_ANNOUNCEMENT = 'Explanations for gaps and risks are ready.';

export const FILTER_FAILED_MESSAGE = 'Could not apply the filters.';
export const FILTER_INVALID_MESSAGE = 'These filters are no longer valid, so they were cleared.';

export function filterResultAnnouncement(matchedTaskCount: number): string {
  return matchedTaskCount === 0
    ? 'No tasks match these filters.'
    : `${formatCount(matchedTaskCount, 'task', 'tasks')} ${matchedTaskCount === 1 ? 'matches' : 'match'}.`;
}

export function estimateSavedAnnouncement(versionNumber: number): string {
  return `Estimate saved. Now plan version ${String(versionNumber)}. Assignments were recalculated.`;
}

export function planLoadedAnnouncement(versionNumber: number): string {
  return `Plan version ${String(versionNumber)} loaded.`;
}

export function commentaryReadyAnnouncement(suggestionCount: number): string {
  return suggestionCount === 0
    ? 'Explanations ready. No suggestions.'
    : `Explanations ready. ${formatCount(suggestionCount, 'suggestion', 'suggestions')}.`;
}

/** The toast and the spoken message after an apply; the tasks it pinned are the ones to unpin to undo it. */
export function suggestionAppliedConfirmation(
  suggestionId: string,
  versionNumber: number,
  pinnedTaskIds: readonly string[],
): string {
  return `Applied suggestion ${suggestionId}. Now plan version ${String(versionNumber)}. To undo, unpin ${pinnedTaskIds.join(', ')}.`;
}

export function taskUnpinnedAnnouncement(taskId: string, versionNumber: number): string {
  return `${taskId} unpinned. Now plan version ${String(versionNumber)}. Assignments were recalculated.`;
}

/** "T2 moved from Asha to Ben" for a repin, "T2 pinned to Ben" otherwise, then the version. */
export function taskPinnedAnnouncement(
  taskId: string,
  toName: string,
  fromName: string | null,
  versionNumber: number,
): string {
  const what = fromName === null ? `pinned to ${toName}` : `moved from ${fromName} to ${toName}`;
  return `${taskId} ${what}. Now plan version ${String(versionNumber)}. Assignments were recalculated.`;
}

/** Added to the pin announcement when the pin left the task without a person. */
export function pinLeftUnassignedAnnouncement(
  taskId: string,
  name: string,
  reason: 'PinnedMemberNotQualified' | 'PinnedMemberOverCapacity',
): string {
  return reason === 'PinnedMemberNotQualified'
    ? `${taskId} is unassigned: ${name} is not qualified.`
    : `${taskId} is unassigned: ${name} does not have enough hours.`;
}

/** The two reasons a pin leaves a task without a person. */
const PIN_REASONS = ['PinnedMemberNotQualified', 'PinnedMemberOverCapacity'] as const;

/** What a screen reader hears after a pin or unpin saved: the move, the version, and a left-over gap. */
export function pinSavedAnnouncement(
  next: PlanVersion,
  taskId: string,
  memberId: string | null,
): string {
  if (memberId === null) {
    return taskUnpinnedAnnouncement(taskId, next.number);
  }
  const change = next.pinChanges?.find((entry) => entry.taskId === taskId);
  const task = next.tasks.find((entry) => entry.taskId === taskId);
  const name = change?.toMemberName ?? task?.pinnedMemberName ?? 'the person';
  const said = taskPinnedAnnouncement(taskId, name, change?.fromMemberName ?? null, next.number);
  const reason = PIN_REASONS.find((entry) => entry === task?.unassignedReason);
  return reason === undefined
    ? said
    : `${said} ${pinLeftUnassignedAnnouncement(taskId, name, reason)}`;
}

/** The API's own sentence for 409 `Plans.RunInProgress`, used when the response carries none. */
export const RUN_IN_PROGRESS_MESSAGE =
  'A new planning run is in progress. Edit the plan after it ends.';
/** Said politely when the run that made the plan read-only ends while the reader is on Plan. */
export const PLAN_EDITABLE_AGAIN_ANNOUNCEMENT = 'The plan can be edited again.';
/** The id of the read-only note: every unavailable edit control is described by it. */
export const PLAN_READ_ONLY_NOTE_ID = 'plan-read-only-note';
/** The note above a plan that cannot be edited while the latest run is Running. */
export const PLAN_READ_ONLY_NOTE =
  'A new planning run is in progress. This plan is read-only until it ends.';
