// The words of the plan version history (docs/ux/plan-hierarchy.md, Day 7a).

export const VERSIONS_LOADING_LABEL = 'Loading versions…';
export const VERSIONS_LOAD_FAILED_MESSAGE = 'Versions could not be loaded.';
export const COMPARING_LABEL = 'Comparing…';
export const COMPARE_FAILED_MESSAGE = 'The versions could not be compared.';
export const COMPARE_SAME_VERSION_MESSAGE = 'Choose two different versions.';
export const NOT_ENOUGH_VERSIONS_MESSAGE = 'Compare and restore need at least two versions.';
export const RESTORE_STALE_MESSAGE =
  'The plan has changed since you opened it. Reload it and try again.';
export const RESTORE_FAILED_MESSAGE = 'Could not restore the version. Try again.';
export const VERSION_MISSING_HEADING = 'This version does not exist in this project.';
export const VERSION_MISSING_MESSAGE = 'Go back to the current version to continue.';
export const BACK_TO_CURRENT_LABEL = 'Back to current version';
export const EXPLANATIONS_FOR_CURRENT_ONLY_MESSAGE =
  'Explanations are written for the current version.';

export function restoreCurrentMessage(versionNumber: number): string {
  return `Version ${String(versionNumber)} is already the current version.`;
}

export function restoreHeading(versionNumber: number): string {
  return `Restore version ${String(versionNumber)}?`;
}

export function restoreMessage(
  versionNumber: number,
  nextNumber: number,
  currentNumber: number,
): string {
  const stay =
    versionNumber + 1 === currentNumber
      ? `Version ${String(currentNumber)} stays`
      : `Versions ${String(versionNumber + 1)} to ${String(currentNumber)} stay`;
  return `Version ${String(nextNumber)} is saved with the plan of version ${String(versionNumber)}, exactly as it was then: the team, hours and pins of that time. ${stay} in the list.`;
}

export function restoredAnnouncement(nextNumber: number, restoredFromNumber: number): string {
  return `Version ${String(nextNumber)} is now current, restored from version ${String(restoredFromNumber)}.`;
}

export function viewingAnnouncement(versionNumber: number): string {
  return `Viewing version ${String(versionNumber)}. It is read-only.`;
}

export function readOnlyNoteMessage(versionNumber: number): string {
  return `Read-only: this is version ${String(versionNumber)}.`;
}
