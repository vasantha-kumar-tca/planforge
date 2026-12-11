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

export const TEAM_GONE_MESSAGE = 'This team no longer exists.';

export const TEAM_SAVE_UNREACHABLE_MESSAGE =
  'Could not save the team. Try again. If it keeps failing, check that the ReqMapper API is running.';

function memberCountLabel(count: number): string {
  return `${String(count)} ${count === 1 ? 'member' : 'members'}`;
}

export function teamCreatedMessage(name: string): string {
  return `Team ${name} created.`;
}

export function teamRenamedMessage(name: string): string {
  return `Team renamed to ${name}.`;
}

export function teamDeletedMessage(name: string, memberCount: number): string {
  if (memberCount === 0) {
    return `Team ${name} deleted.`;
  }
  const verb = memberCount === 1 ? 'now has' : 'now have';
  return `Team ${name} deleted. Its ${memberCountLabel(memberCount)} ${verb} no team.`;
}

export function teamMembersSavedMessage(name: string, memberCount: number): string {
  return `${name} now has ${memberCountLabel(memberCount)}.`;
}

export function filteredMessage(memberCount: number): string {
  return `Filtered: ${memberCountLabel(memberCount)}.`;
}

export function unfilteredMessage(memberCount: number): string {
  return `Showing all ${memberCountLabel(memberCount)}.`;
}
