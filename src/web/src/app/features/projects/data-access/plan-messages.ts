import { formatCount } from '../../../shared/format/format-count';

// The words the plan store shows the user. They follow docs/ux/planning-run.md, section 5.8.

export const PLAN_LOADING_LABEL = 'Loading the plan…';
export const CHARTS_LOADING_LABEL = 'Loading the charts…';
export const PLAN_LOAD_FAILED_HEADING = 'Could not load the plan';
export const PLAN_MISSING_HEADING = 'The plan could not be found.';
export const PLAN_MISSING_MESSAGE = 'Refresh status to check the run.';

export const ESTIMATE_CONFLICT_MESSAGE =
  'The plan changed while you were editing. Your change was not saved. The latest version is shown.';
export const ESTIMATE_UNKNOWN_TASK_MESSAGE =
  'This task is no longer in the plan. The latest plan is shown.';
export const ESTIMATE_PROJECT_GONE_MESSAGE =
  'This project no longer exists. Your change was not saved.';
export const ESTIMATE_SAVE_FAILED_MESSAGE =
  'Could not save the estimate. Your value is still here. Try again.';
export const ESTIMATE_INVALID_MESSAGE = 'Enter a valid number of hours.';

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
