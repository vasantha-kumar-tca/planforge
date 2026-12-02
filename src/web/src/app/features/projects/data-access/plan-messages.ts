// The words the plan store shows the user. They follow docs/ux/planning-run.md, section 5.8.

export const PLAN_LOADING_LABEL = 'Loading the plan…';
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

export function estimateSavedAnnouncement(versionNumber: number): string {
  return `Estimate saved. Now plan version ${String(versionNumber)}. Assignments were recalculated.`;
}

export function planLoadedAnnouncement(versionNumber: number): string {
  return `Plan version ${String(versionNumber)} loaded.`;
}
