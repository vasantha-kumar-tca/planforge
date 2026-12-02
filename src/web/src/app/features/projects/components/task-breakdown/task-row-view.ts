import { type PlanTask, type UnassignedReason } from '../../models/plan.model';

/** The words for a task nobody could take. The API gives the reason, this gives it a sentence. */
export const UNASSIGNED_REASON_TEXT: Readonly<Record<UnassignedReason, string>> = {
  NoQualifiedMember: 'No qualified person in the pool',
  InsufficientCapacity: 'Not enough available hours',
};

/** What a deleted pool member is called. */
export const FORMER_MEMBER_NAME = 'Former member';

export interface AssignmentView {
  readonly memberId: string;
  readonly text: string;
}

/** One task as the table and the stacked cards show it: ready-made text, no logic left. */
export interface TaskRowView {
  readonly taskId: string;
  readonly title: string;
  readonly layer: string;
  readonly skill: string;
  readonly skillLabel: string;
  readonly dependencies: readonly string[];
  readonly hours: string;
  readonly assignments: readonly AssignmentView[];
  readonly isSplit: boolean;
  readonly unassignedText: string | null;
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

function toRow(task: PlanTask, titlesById: ReadonlyMap<string, string>): TaskRowView {
  const name = `${task.taskId} ${task.title}`;
  return {
    taskId: task.taskId,
    title: task.title,
    layer: task.layer,
    skill: task.skillName,
    skillLabel: `Level ${String(task.minimumProficiency)}+`,
    dependencies: dependencyLabels(task, titlesById),
    hours: `${String(task.estimatedHours)} h`,
    assignments: task.assignments.map((assignment) => ({
      memberId: assignment.memberId,
      text: `${assignment.memberName ?? FORMER_MEMBER_NAME} ${String(assignment.hours)} h`,
    })),
    isSplit: task.assignments.length > 1,
    unassignedText:
      task.unassignedReason === null ? null : UNASSIGNED_REASON_TEXT[task.unassignedReason],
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
