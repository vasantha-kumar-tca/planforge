import { FORMER_MEMBER_NAME } from '../../../shared/format/former-member-name';
import { type OverflowMenuItem } from '../../../shared/ui/overflow-menu/overflow-menu';
import { type StatusTone } from '../../../shared/ui/status-chip/status-chip';
import { type PlanTask, type UnassignedReason } from '../models/plan.model';

/** The words for a task nobody could take. The API gives the reason, this gives it a sentence. */
export const UNASSIGNED_REASON_TEXT: Readonly<Record<UnassignedReason, string>> = {
  NoQualifiedMember: 'No qualified person in the pool',
  InsufficientCapacity: 'Not enough available hours',
};

/** The status chip a task row shows, if any. A person nobody has the skill for is a skill gap. */
export interface TaskChipView {
  readonly label: string;
  readonly tone: StatusTone;
}

const SKILL_GAP_CHIP: TaskChipView = { label: 'Skill gap', tone: 'gap' };
const UNASSIGNED_CHIP: TaskChipView = { label: 'Unassigned', tone: 'gap' };
const SPLIT_CHIP: TaskChipView = { label: 'Split', tone: 'neutral' };

const TASK_MENU: readonly OverflowMenuItem[] = [
  { id: 'open', label: 'Open details' },
  { id: 'edit', label: 'Edit estimate' },
];

function chipOf(task: PlanTask): TaskChipView | null {
  if (task.unassignedReason === 'NoQualifiedMember') {
    return SKILL_GAP_CHIP;
  }
  if (task.unassignedReason !== null) {
    return UNASSIGNED_CHIP;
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
  readonly chip: TaskChipView | null;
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

function assigneeTextOf(
  assignments: readonly AssignmentView[],
  unassignedText: string | null,
): string {
  return unassignedText ?? assignments.map((assignment) => assignment.text).join(', ');
}

function toRow(task: PlanTask, titlesById: ReadonlyMap<string, string>): TaskRowView {
  const name = `${task.taskId} ${task.title}`;
  const assignments = task.assignments.map((assignment) => ({
    memberId: assignment.memberId,
    text: `${assignment.memberName ?? FORMER_MEMBER_NAME} ${String(assignment.hours)} h`,
  }));
  const unassignedText =
    task.unassignedReason === null ? null : UNASSIGNED_REASON_TEXT[task.unassignedReason];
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
    assigneeText: assigneeTextOf(assignments, unassignedText),
    chip: chipOf(task),
    name,
    moreLabel: `More actions for ${name}`,
    menu: TASK_MENU,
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
