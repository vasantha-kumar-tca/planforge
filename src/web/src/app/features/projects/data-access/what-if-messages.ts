// The words of the Rebalance chat (docs/ux/what-if-chat.md, Day 7b).

export const WHAT_IF_HEADING = 'Rebalance the plan';
export const WHAT_IF_INTRO =
  'Describe a change in your own words, for example “Rahul is on leave for two weeks”. Names are sent to the AI model to read your message. Nothing is saved until you apply it.';
export const WHAT_IF_EMPTY_TEXT = 'No changes yet. Describe one below.';
export const WHAT_IF_READING_LABEL = 'Reading your message…';
export const WHAT_IF_NO_CHANGES_TEXT =
  'That message does not describe a change to this plan, so nothing was changed. Here you can rebalance the team: leave, weekly hours, adding or removing a person, or pinning a task to someone. For example: “Rahul is on leave for two weeks”.';
export const WHAT_IF_UNRECOGNISED_NOTE =
  'Part of your message did not describe a change and was ignored.';
export const WHAT_IF_FIELD_ERROR = 'Write a change, up to 500 characters.';
export const WHAT_IF_MAX_LENGTH = 500;
export const WHAT_IF_REJECTED_HEADING = 'Some changes can no longer be made:';
export const WHAT_IF_STALE_MESSAGE =
  'The plan changed after this preview. Send your message again.';
export const WHAT_IF_NOT_CONFIGURED_MESSAGE =
  'The AI model is not set up, so sentences cannot be read. Pins can still be changed on each task.';
export const WHAT_IF_UNAVAILABLE_MESSAGE = 'The AI model did not answer. Try again.';
export const WHAT_IF_INVALID_RESPONSE_MESSAGE =
  'The AI model gave an answer that could not be used. Nothing was changed. Try again or rephrase.';
export const WHAT_IF_MISSING_MESSAGE = 'This plan no longer exists.';
export const WHAT_IF_NETWORK_MESSAGE = 'Could not reach the server. Try again.';

export function whatIfNotCurrentMessage(versionNumber: number): string {
  return `Version ${String(versionNumber)} is not the current version. Restore it to change it.`;
}

export function whatIfAppliedText(versionNumber: number): string {
  return `Saved as version ${String(versionNumber)}. Explanations for it can be asked for on the plan.`;
}

export function whatIfApplyLabel(nextNumber: number): string {
  return `Apply as version ${String(nextNumber)}`;
}

export function whatIfQuestionText(mentionedName: string): string {
  return `Which ${mentionedName} do you mean?`;
}

export function whatIfCompareLabel(previousNumber: number): string {
  return `Compare with version ${String(previousNumber)}`;
}

export function whatIfAppliedAnnouncement(versionNumber: number): string {
  return `Version ${String(versionNumber)} saved from your rebalance changes.`;
}
