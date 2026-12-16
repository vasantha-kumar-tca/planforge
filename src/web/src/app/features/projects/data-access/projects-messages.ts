// The words the stores show the user after an action. They follow docs/ux/projects.md.

export const PROJECT_SAVE_UNREACHABLE_MESSAGE =
  'Could not save the project. Your changes are still here; try Save again. If it keeps failing, check that the PlanForge API is running.';

export const PROJECT_SAVE_UNREADABLE_MESSAGE =
  'The request could not be read. Try Save again; if it keeps failing, reload the page.';

export const UPLOAD_NETWORK_MESSAGE =
  'The upload stopped because the connection was lost. Check that the PlanForge API is running, then try again.';

export const UPLOAD_PROJECT_GONE_MESSAGE =
  'This project no longer exists, so the document was not added.';

export const UPLOAD_SERVER_MESSAGE = 'The document could not be added. Try again.';

export const PASTE_ADDED_MESSAGE = 'Pasted text added. Processing has started.';

export const LIVE_PROGRESS_LOST_MESSAGE =
  'Live progress lost. The document may still be processing.';

export const REFRESHING_STATUS_MESSAGE = 'Checking the status…';

export const REFRESH_FAILED_MESSAGE = 'Could not get the status. Try again.';

export function projectSavedMessage(name: string): string {
  return `Saved changes to ${name}.`;
}

export function projectDeletedMessage(name: string): string {
  return `Deleted ${name}.`;
}

export function projectAlreadyDeletedMessage(name: string): string {
  return `${name} was already deleted.`;
}

export function projectDeleteFailedMessage(name: string): string {
  return `Could not delete ${name}. Try again.`;
}

export function projectCreatedMessage(name: string): string {
  return `Created ${name}. Next, add its requirements.`;
}

export function uploadTooLargeMessage(fileName: string, maxSize: string): string {
  return `${fileName}: The file is larger than the ${maxSize} limit. Split it into smaller documents.`;
}

export function uploadRejectedMessage(fileName: string, apiMessage: string): string {
  return `${fileName}: ${apiMessage}`;
}

export function uploadingAnnouncement(fileNames: readonly string[]): string {
  const first = fileNames.at(0);
  return fileNames.length === 1 && first !== undefined
    ? `Uploading ${first}.`
    : `Uploading ${String(fileNames.length)} files.`;
}

/** "1 chunk" or "12 chunks". */
export function chunkCountLabel(chunkCount: number | null): string {
  const count = chunkCount ?? 0;
  return `${String(count)} ${count === 1 ? 'chunk' : 'chunks'}`;
}

export function documentReadyAnnouncement(fileName: string, chunkCount: number | null): string {
  return `${fileName} is ready: ${chunkCountLabel(chunkCount)}.`;
}

export function documentFailedAnnouncement(fileName: string, reason: string): string {
  return `${fileName} failed: ${reason}`;
}

export function liveProgressLostAnnouncement(fileName: string): string {
  return `Live progress lost for ${fileName}.`;
}

export function uploadStoppedAnnouncement(fileName: string): string {
  return `Stopped uploading ${fileName}.`;
}

export function documentDeletedAnnouncement(fileName: string): string {
  return `Deleted ${fileName}.`;
}

export function documentAlreadyDeletedMessage(fileName: string): string {
  return `${fileName} was already deleted.`;
}

export function documentDeleteFailedMessage(fileName: string): string {
  return `Could not delete ${fileName}. Try again.`;
}

export function documentGoneAnnouncement(fileName: string): string {
  return `${fileName} is no longer in this project.`;
}
