// The words the planning stores show the user. They follow docs/ux/planning-run.md.

export const PLANNING_LOAD_FAILED_HEADING = 'Could not load planning';
export const PLANNING_LOAD_FAILED_MESSAGE =
  'The ReqMapper API did not respond. Check that it is running, then try again.';

export const PLANNING_LOADING_LABEL = 'Loading planning…';
export const BLUEPRINT_LOADING_LABEL = 'Loading the blueprint…';
export const BLUEPRINT_LOAD_FAILED_HEADING = 'Could not load the blueprint';

export const START_PROJECT_GONE_MESSAGE = 'This project no longer exists.';
export const START_FAILED_MESSAGE = 'Could not start planning. Try again.';
export const RUN_GONE_MESSAGE = 'The planning run no longer exists.';
export const RETRY_FAILED_MESSAGE = 'Could not retry. Try again.';
export const APPROVE_FAILED_MESSAGE =
  'Could not approve the blueprint. Your swaps are still here. Try again.';
export const BLUEPRINT_CHANGED_MESSAGE = 'The blueprint changed. Refresh it and review again.';
export const NOT_RESUMABLE_MESSAGE = 'This run cannot be resumed. Start a new run.';
export const REFRESH_FAILED_MESSAGE = 'Could not get the status. Try again.';

export const CHECKING_SCOPE_ANNOUNCEMENT = 'Checking the documents describe something to build.';
export const NEEDS_CLARIFICATION_ANNOUNCEMENT = 'Planning stopped: the documents need more detail.';
export const ANALYSING_ANNOUNCEMENT = 'Analysing documents.';
export const DESIGNING_ANNOUNCEMENT = 'Designing the technology blueprint.';
export const EXTERNAL_CALL_REFUSED_ANNOUNCEMENT = 'External call refused.';
export const BLUEPRINT_READY_ANNOUNCEMENT = 'The blueprint is ready for your review.';
export const DECOMPOSING_ANNOUNCEMENT = 'Breaking the work into tasks.';
export const ALLOCATING_ANNOUNCEMENT = 'Assigning people within capacity.';
export const REVIEWING_RISKS_ANNOUNCEMENT = 'Reviewing gaps and risks.';
export const PLAN_READY_ANNOUNCEMENT = 'Plan version 1 is ready.';
export const BLUEPRINT_APPROVED_ANNOUNCEMENT = 'Blueprint approved.';
export const PROGRESS_LOST_ANNOUNCEMENT = 'Live progress lost.';

export function swapSavedAnnouncement(layer: string): string {
  return `Swap saved for ${layer}.`;
}

export function swapUndoneAnnouncement(layer: string): string {
  return `Swap undone for ${layer}.`;
}

export function swapsPendingAnnouncement(count: number): string {
  return `${swapsPendingText(count)}.`;
}

export function reviewedAnnouncement(reviewed: number, total: number): string {
  return `${String(reviewed)} of ${String(total)} reviewed.`;
}

/** The review progress line, for example "3 of 10 reviewed · 1 swap pending". */
export function reviewProgressText(reviewed: number, total: number, swaps: number): string {
  const progress = `${String(reviewed)} of ${String(total)} reviewed`;
  return swaps === 0 ? progress : `${progress} · ${swapsPendingText(swaps)}`;
}

function swapsPendingText(count: number): string {
  return `${String(count)} ${count === 1 ? 'swap' : 'swaps'} pending`;
}

/** Said when a locked step hands over to Requirements because a new run started. */
export const PLANNING_STARTED_ANNOUNCEMENT = 'Planning started. Progress shows under Requirements.';
