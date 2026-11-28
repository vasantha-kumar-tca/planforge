// The words the store shows the user after an action. They follow docs/ux/resource-pool.md.

export const SAVE_UNREACHABLE_MESSAGE =
  'Could not save the team member. Your changes are still here; try Save again. If it keeps failing, check that the ReqMapper API is running.';

export const SAVE_UNREADABLE_MESSAGE =
  'The request could not be read. Try Save again; if it keeps failing, reload the page.';

export function addedMessage(name: string): string {
  return `Added ${name} to the resource pool.`;
}

export function savedMessage(name: string): string {
  return `Saved changes to ${name}.`;
}

export function deletedMessage(name: string): string {
  return `Deleted ${name}.`;
}

export function alreadyRemovedMessage(name: string): string {
  return `${name} was already removed from the resource pool.`;
}

export function deleteFailedMessage(name: string): string {
  return `Could not delete ${name}. Try again.`;
}
