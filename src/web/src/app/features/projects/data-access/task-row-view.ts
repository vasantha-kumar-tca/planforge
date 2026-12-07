import { FORMER_MEMBER_NAME } from '../../../shared/format/former-member-name';
import { type OverflowMenuItem } from '../../../shared/ui/overflow-menu/overflow-menu';
import { type StatusTone } from '../../../shared/ui/status-chip/status-chip';
import { type PlanTask, type UnassignedReason } from '../models/plan.model';

export const NO_QUALIFIED_MEMBER_TEXT = 'No qualified person in the pool';
export const INSUFFICIENT_CAPACITY_TEXT = 'Not enough available hours';

/**
 * The words for a task nobody could take, as the task panel shows them. The API gives the
 * reason, this gives it a sentence. The pin reasons name the person, so they need the task.
 */
export function unassignedReasonText(task: PlanTask, reason: UnassignedReason): string {
  switch (reason) {
    case 'NoQualifiedMember':
      return NO_QUALIFIED_MEMBER_TEXT;
    case 'InsufficientCapacity':
      return INSUFFICIENT_CAPACITY_TEXT;
    case 'PinnedMemberNotQualified':
      return `Pinned to ${pinnedName(task)}, who does not have ${task.skillName} at level ${String(task.minimumProficiency)}+. Pin someone else or unpin the task.`;
    case 'PinnedMemberOverCapacity':
      return `Pinned to ${pinnedName(task)}, who does not have enough available hours for the whole task (${String(task.estimatedHours)} h). Pin someone else, unpin, or lower the estimate.`;
  }
}

/** The short reason in the People cell: the same as the panel's, except for the pin reasons. */
function unassignedShortText(task: PlanTask, reason: UnassignedReason): string {
  switch (reason) {
    case 'PinnedMemberNotQualified':
      return `Pinned to ${pinnedName(task)} · not qualified`;
    case 'PinnedMemberOverCapacity':
      return `Pinned to ${pinnedName(task)} · not enough hours`;
    case 'NoQualifiedMember':
    case 'InsufficientCapacity':
      return unassignedReasonText(task, reason);
  }
}

function pinnedName(task: PlanTask): string {
  return task.pinnedMemberName ?? FORMER_MEMBER_NAME;
}

/** The status chip a task row shows, if any. A person nobody has the skill for is a skill gap. */
export interface TaskChipView {
  readonly label: string;
  readonly tone: StatusTone;
}

const SKILL_GAP_CHIP: TaskChipView = { label: 'Skill gap', tone: 'gap' };
const UNASSIGNED_CHIP: TaskChipView = { label: 'Unassigned', tone: 'gap' };
const SPLIT_CHIP: TaskChipView = { label: 'Split', tone: 'neutral' };
const PINNED_CHIP: TaskChipView = { label: 'Pinned', tone: 'neutral' };

const OPEN_AND_EDIT: readonly OverflowMenuItem[] = [
  { id: 'open', label: 'Open details' },
  { id: 'edit', label: 'Edit estimate' },
];
const TASK_MENU: readonly OverflowMenuItem[] = [
  ...OPEN_AND_EDIT,
  { id: 'pin', label: 'Pin to a person…' },
];
const PINNED_TASK_MENU: readonly OverflowMenuItem[] = [
  ...OPEN_AND_EDIT,
  { id: 'pin', label: 'Change pin…' },
  { id: 'unpin', label: 'Unpin' },
];

function chipOf(task: PlanTask): TaskChipView | null {
  if (task.unassignedReason === 'NoQualifiedMember') {
    return SKILL_GAP_CHIP;
  }
  if (task.unassignedReason !== null) {
    return UNASSIGNED_CHIP;
  }
  if (task.pinnedMemberId !== null) {
    return PINNED_CHIP;
  }
  return task.assignments.length > 1 ? SPLIT_CHIP : null;
}

export interface AssignmentView {
  readonly memberId: string;
  readonly text: string;
}

/** One task as the table and the stacked cards show it: ready-made text, no logic left. */
export interface TaskRowView {
  readonly taskId: string;
  readonly storyId: string;
  readonly epicId: string;
  readonly title: string;
  readonly layer: string;
  readonly skill: string;
  readonly skillLabel: string;
  readonly dependencies: readonly string[];
  readonly hours: string;
  /** The estimate as a number, the starting text of the hours editor. */
  readonly estimatedHours: number;
  readonly assignments: readonly AssignmentView[];
  readonly isSplit: boolean;
  readonly unassignedText: string | null;
  /** Who does the task, or why nobody does, as one line for the table. */
  readonly assigneeText: string;
  /** The same, one entry per person, for a cell that lists them one under the other. */
  readonly assigneeLines: readonly string[];
  readonly chip: TaskChipView | null;
  /** Pinned to a person: the People cell and the panel show the pin. */
  readonly pinned: boolean;
  /** The pinned person ("Former member" for a deleted one), or null when not pinned. */
  readonly pinnedTo: string | null;
  /** Hidden text before the People cell's name, when the pin icon stands for "Pinned to". */
  readonly pinnedPrefix: string;
  readonly name: string;
  readonly moreLabel: string;
  readonly menu: readonly OverflowMenuItem[];
  readonly editLabel: string;
  readonly saveLabel: string;
  readonly cancelLabel: string;
  readonly hoursLabel: string;
}

/** Task IDs become "{id} {title}" from the same version; an ID with no task stays as it is. */
function dependencyLabels(task: PlanTask, titlesById: ReadonlyMap<string, string>): string[] {
  return task.dependsOn.map((id) => {
    const title = titlesById.get(id);
    return title === undefined ? id : `${id} ${title}`;
  });
}

function assigneeLinesOf(
  assignments: readonly AssignmentView[],
  unassignedText: string | null,
): readonly string[] {
  return unassignedText === null
    ? assignments.map((assignment) => assignment.text)
    : [unassignedText];
}

function toRow(task: PlanTask, titlesById: ReadonlyMap<string, string>): TaskRowView {
  const name = `${task.taskId} ${task.title}`;
  const assignments = task.assignments.map((assignment) => ({
    memberId: assignment.memberId,
    text: `${assignment.memberName ?? FORMER_MEMBER_NAME} ${String(assignment.hours)} h`,
  }));
  const reason = task.unassignedReason;
  const unassignedText = reason === null ? null : unassignedReasonText(task, reason);
  const assigneeLines = assigneeLinesOf(
    assignments,
    reason === null ? null : unassignedShortText(task, reason),
  );
  const pinned = task.pinnedMemberId !== null;
  return {
    taskId: task.taskId,
    storyId: task.storyId,
    epicId: task.epicId,
    title: task.title,
    layer: task.layer,
    skill: task.skillName,
    skillLabel: `Level ${String(task.minimumProficiency)}+`,
    dependencies: dependencyLabels(task, titlesById),
    hours: `${String(task.estimatedHours)} h`,
    estimatedHours: task.estimatedHours,
    assignments,
    isSplit: task.assignments.length > 1,
    unassignedText,
    assigneeText: assigneeLines.join(', '),
    assigneeLines,
    chip: chipOf(task),
    pinned,
    pinnedTo: pinned ? pinnedName(task) : null,
    pinnedPrefix: pinned && reason === null ? 'Pinned to ' : '',
    name,
    moreLabel: `More actions for ${name}`,
    menu: pinned ? PINNED_TASK_MENU : TASK_MENU,
    editLabel: `Edit estimate for ${name}`,
    saveLabel: `Save estimate for ${task.taskId}`,
    cancelLabel: `Cancel editing ${task.taskId}`,
    hoursLabel: `Estimated hours for ${name}`,
  };
}

export function toTaskRows(tasks: readonly PlanTask[]): TaskRowView[] {
  const titlesById = new Map(tasks.map((task) => [task.taskId, task.title]));
  return tasks.map((task) => toRow(task, titlesById));
}
