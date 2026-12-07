import { FORMER_MEMBER_NAME } from '../../../shared/format/former-member-name';
import {
  type AllocationSuggestion,
  type CommentaryViewState,
  type MemberUtilisation,
  type PlanCommentary,
  type PlanTask,
  type RejectedSuggestion,
  type RejectionReason,
  type SuggestedPin,
} from '../models/plan.model';

/** What the plan holds that a suggestion refers to by ID: tasks and the people with their hours. */
export interface CommentaryLookups {
  readonly tasks: ReadonlyMap<string, PlanTask>;
  readonly members: readonly MemberUtilisation[];
}

/**
 * One line of a suggestion. `text` has arrows for the eye (hidden from assistive technology);
 * `spoken` says the same with words, so a screen reader reads "from 120 to 144 h", not "arrow".
 */
export interface CommentaryLine {
  readonly text: string;
  readonly spoken: string;
}

export interface SuggestionView {
  readonly id: string;
  readonly reason: string;
  /** "T9 Interview slots API: Dev 24 h → Chen, whole task", one line per pin. */
  readonly changes: readonly CommentaryLine[];
  readonly hours: CommentaryLine | null;
  /** "T11 Reminder emails (was unassigned)"; null when the suggestion assigns nothing new. */
  readonly assigns: string | null;
  /** The tasks the suggestion does not pin whose person changes, with the new person. */
  readonly moves: CommentaryLine | null;
  /** The pinned task IDs, to say what to unpin to undo the suggestion. */
  readonly taskIds: readonly string[];
}

export interface RejectedView {
  /** "Not applied: …", the C# reason. */
  readonly refusal: string;
  readonly changes: readonly CommentaryLine[];
  /** The matcher's own text, shown in quotation marks and never trusted. */
  readonly suggested: string;
}

/** What a task's details panel shows under "Why". */
export interface TaskCommentaryView {
  readonly state: 'loading' | 'unavailable' | 'none' | 'ready' | 'currentOnly';
  /** "Anna Berg: Anna knows SQL." or the text alone for a task nobody got. */
  readonly explanations: readonly string[];
  /** A C# note that an unconfirmed skill group could match the task; null when there is none. */
  readonly skillGroupingHint: string | null;
  /** "Named in suggestion SG1.": points to the suggestions that name the task; null when none does. */
  readonly namedIn: string | null;
}

const SAME_TEXT = (text: string): CommentaryLine => ({ text, spoken: text });

function nameOf(name: string | null): string {
  return name ?? FORMER_MEMBER_NAME;
}

function taskLabel(taskId: string, tasks: ReadonlyMap<string, PlanTask>): string {
  const task = tasks.get(taskId);
  return task === undefined ? taskId : `${taskId} ${task.title}`;
}

function currentAssignees(taskId: string, tasks: ReadonlyMap<string, PlanTask>): string {
  const assignments = tasks.get(taskId)?.assignments ?? [];
  return assignments.length === 0
    ? 'unassigned'
    : assignments
        .map((assignment) => `${nameOf(assignment.memberName)} ${String(assignment.hours)} h`)
        .join(', ');
}

function arrowLine(before: string, after: string): CommentaryLine {
  return { text: `${before} → ${after}`, spoken: `${before} to ${after}` };
}

function changeLine(pin: SuggestedPin, lookups: CommentaryLookups): CommentaryLine {
  const label = taskLabel(pin.taskId, lookups.tasks);
  const target = `${nameOf(pin.memberName)}, whole task`;
  return lookups.tasks.has(pin.taskId)
    ? arrowLine(`${label}: ${currentAssignees(pin.taskId, lookups.tasks)}`, target)
    : SAME_TEXT(`${label}: ${target}`);
}

function hoursLine(
  suggestion: AllocationSuggestion,
  members: readonly MemberUtilisation[],
): CommentaryLine | null {
  if (suggestion.hoursChanges.length === 0) {
    return null;
  }
  const parts = suggestion.hoursChanges.map((change) => {
    const available = members.find((member) => member.memberId === change.memberId)?.availableHours;
    const of = available === undefined ? '' : ` of ${String(available)} h`;
    const name = nameOf(change.memberName);
    return {
      text: `${name} ${String(change.fromHours)} → ${String(change.toHours)} h${of}`,
      spoken: `${name} from ${String(change.fromHours)} to ${String(change.toHours)} h${of}`,
    };
  });
  return {
    text: parts.map((part) => part.text).join(' · '),
    spoken: parts.map((part) => part.spoken).join('; '),
  };
}

function movesLine(
  suggestion: AllocationSuggestion,
  tasks: ReadonlyMap<string, PlanTask>,
): CommentaryLine | null {
  if (suggestion.movedTasks.length === 0) {
    return null;
  }
  const parts = suggestion.movedTasks.map((moved) =>
    arrowLine(
      `${taskLabel(moved.taskId, tasks)}: ${currentAssignees(moved.taskId, tasks)}`,
      nameOf(moved.memberName),
    ),
  );
  return {
    text: parts.map((part) => part.text).join('; '),
    spoken: parts.map((part) => part.spoken).join('; '),
  };
}

function assignsText(
  suggestion: AllocationSuggestion,
  tasks: ReadonlyMap<string, PlanTask>,
): string | null {
  return suggestion.newlyAssignedTaskIds.length === 0
    ? null
    : suggestion.newlyAssignedTaskIds
        .map((taskId) => `${taskLabel(taskId, tasks)} (was unassigned)`)
        .join(', ');
}

export function toSuggestionViews(
  commentary: PlanCommentary | null,
  lookups: CommentaryLookups,
): SuggestionView[] {
  return (commentary?.suggestions ?? []).map((suggestion) => ({
    id: suggestion.suggestionId,
    reason: suggestion.reason,
    changes: suggestion.pins.map((pin) => changeLine(pin, lookups)),
    hours: hoursLine(suggestion, lookups.members),
    assigns: assignsText(suggestion, lookups.tasks),
    moves: movesLine(suggestion, lookups.tasks),
    taskIds: suggestion.pins.map((pin) => pin.taskId),
  }));
}

/** "{task}" of the reason copy: "T4 Title", the bare ID when the plan lacks the task, null without an ID. */
function affectedOf(
  rejected: RejectedSuggestion,
  tasks: ReadonlyMap<string, PlanTask>,
): string | null {
  return rejected.affectedTaskId === null ? null : taskLabel(rejected.affectedTaskId, tasks);
}

/** What the refused suggestion would have done wrong: the task it names, and that task's label ("T4 Title"). */
interface Refusal {
  readonly affectedId: string | null;
  readonly affected: string | null;
}

const REFUSALS: Readonly<Record<RejectionReason, (refusal: Refusal) => string>> = {
  UnknownTask: ({ affectedId }) =>
    affectedId === null
      ? 'it names a task that is not in this plan.'
      : `it names a task that is not in this plan: ${affectedId}.`,
  UnknownMember: () => 'it names a person who is not in the resource pool.',
  MemberNotQualified: ({ affected }) =>
    `a suggested person does not have the skill ${affected ?? 'the task'} needs.`,
  ExceedsAvailableHours: ({ affected }) =>
    `a suggested person does not have enough available hours for the whole of ${affected ?? 'the task'}.`,
  WouldUnassignOtherTask: ({ affected }) =>
    affected === null
      ? 'another task would be left without a person.'
      : `${affected} would be left without a person.`,
  ConflictsWithUserPin: ({ affected }) =>
    affected === null
      ? 'it moves a task you pinned to someone else.'
      : `it moves ${affected}, which you pinned to someone else.`,
  NoChange: () => 'it would not change any assignment.',
};

export function toRejectedViews(
  commentary: PlanCommentary | null,
  tasks: ReadonlyMap<string, PlanTask>,
): RejectedView[] {
  return (commentary?.rejected ?? []).map((rejected) => ({
    refusal: `Not applied: ${REFUSALS[rejected.rejectionReason]({ affectedId: rejected.affectedTaskId, affected: affectedOf(rejected, tasks) })}`,
    changes: rejected.pins.map((pin) =>
      arrowLine(taskLabel(pin.taskId, tasks), `${pin.memberName ?? 'Unknown person'}, whole task`),
    ),
    suggested: rejected.reason,
  }));
}

function namedInText(ids: readonly string[]): string | null {
  if (ids.length === 0) {
    return null;
  }
  return `Named in ${ids.length === 1 ? 'suggestion' : 'suggestions'} ${ids.join(', ')}.`;
}

/** The "Why" of one task, from the commentary of the shown version and the state of its request. */
export function toTaskCommentary(
  taskId: string,
  state: CommentaryViewState,
  commentary: PlanCommentary | null,
): TaskCommentaryView {
  if (state === 'idle' || state === 'loading') {
    return { state: 'loading', explanations: [], skillGroupingHint: null, namedIn: null };
  }
  if (state === 'unavailable' || commentary === null) {
    return { state: 'unavailable', explanations: [], skillGroupingHint: null, namedIn: null };
  }
  const matching = commentary.explanations.filter((explanation) => explanation.taskId === taskId);
  const explanations = matching.map((explanation) =>
    explanation.memberId === null
      ? explanation.text
      : `${nameOf(explanation.memberName)}: ${explanation.text}`,
  );
  const skillGroupingHint =
    matching.find((explanation) => explanation.skillGroupingHint !== null)?.skillGroupingHint ??
    null;
  const namedIn = commentary.suggestions
    .filter((suggestion) => suggestion.pins.some((pin) => pin.taskId === taskId))
    .map((suggestion) => suggestion.suggestionId);
  return {
    state: explanations.length === 0 ? 'none' : 'ready',
    explanations,
    skillGroupingHint,
    namedIn: namedInText(namedIn),
  };
}
