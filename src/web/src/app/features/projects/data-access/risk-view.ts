import { formatCount } from '../../../shared/format/format-count';
import { FORMER_MEMBER_NAME } from '../../../shared/format/former-member-name';
import { type UnassignedReason } from '../models/plan.model';
import { type ExternalReference } from '../models/planning.model';
import {
  type BottleneckFinding,
  type BusFactorFinding,
  type OverloadedFinding,
  type PlanRisks,
  type RiskMemberRef,
  type RiskRecommendation,
  type UnassignableFinding,
} from '../models/risk.model';
import { INSUFFICIENT_CAPACITY_TEXT, NO_QUALIFIED_MEMBER_TEXT } from './task-row-view';

// The words of the gaps and risks region. The API's findings are worded here and never judged:
// no number is compared with a threshold.

export const NO_RECOMMENDATION_TEXT = 'No recommendation yet';
export const PIN_HINT_TEXT = 'Change the pin to assign it.';

/** A person a finding names: a button when the pool still has them, text when it does not. */
export interface RiskPersonView {
  readonly memberId: string;
  /** Null for a person removed from the pool. */
  readonly name: string | null;
}

export interface RiskTaskView {
  readonly taskId: string;
  /** "T14 Payment gateway". */
  readonly label: string;
}

/** The tasks a finding hides behind one toggle: "13 tasks" or "Blocks 13 tasks". */
export interface TaskDisclosureView {
  readonly findingId: string;
  readonly toggleText: string;
  /** What a screen reader says: starts with `toggleText`, then names the finding, so toggles differ. */
  readonly accessibleName: string;
  readonly tasks: readonly RiskTaskView[];
}

/** A task ID to its title, for findings that carry IDs only. */
export type RiskTaskTitles = ReadonlyMap<string, string>;

/** Fewer tasks than this show inline, with no toggle. */
const MIN_TASKS_FOR_DISCLOSURE = 2;

export interface UnassignableRowView {
  readonly findingId: string;
  readonly task: RiskTaskView;
  /** "Stripe, level 4". */
  readonly skillText: string;
  readonly reasonText: string;
  readonly recommendation: RiskRecommendation | null;
  /** The person an Upskill names, and what they have: "has Elastic 2 and 64 h free". */
  readonly upskill: { readonly person: RiskPersonView; readonly text: string } | null;
  /** A pin caused the gap: the pin is the thing to change, and there is no recommendation to wait for. */
  readonly pinHint: string | null;
  /** No recommendation (yet), and not because of a pin. */
  readonly noRecommendation: boolean;
  readonly narrative: string | null;
  readonly references: readonly ExternalReference[];
}

export interface OverloadedRowView {
  readonly findingId: string;
  readonly person: RiskPersonView;
  /** "250 of 256 h · 97.7 %"; the percentage is left out when the API has none. */
  readonly hoursText: string;
  readonly narrative: string | null;
  readonly references: readonly ExternalReference[];
}

export interface BusFactorRowView {
  readonly findingId: string;
  /** "React: only". */
  readonly skillText: string;
  readonly person: RiskPersonView;
  /** Shown inline when there is no disclosure (one task). */
  readonly tasks: readonly RiskTaskView[];
  /** Null for fewer than two tasks. */
  readonly disclosure: TaskDisclosureView | null;
  readonly narrative: string | null;
  readonly references: readonly ExternalReference[];
}

export interface BottleneckRowView {
  readonly findingId: string;
  readonly task: RiskTaskView;
  /** "Blocks 3 tasks"; "Blocks 1 task" when there is no toggle. */
  readonly blocksText: string;
  /** The tasks that wait for this one, shown inline when there is no disclosure. */
  readonly dependants: readonly RiskTaskView[];
  /** Null for fewer than two dependants; its toggle reads `blocksText`. */
  readonly disclosure: TaskDisclosureView | null;
  /** The cause is a sentence around the people: `{causePrefix}{people}{causeSuffix}`. */
  readonly causePrefix: string;
  readonly people: readonly RiskPersonView[];
  readonly causeSuffix: string;
  readonly narrative: string | null;
  readonly references: readonly ExternalReference[];
}

export interface RiskRowsView {
  readonly unassignable: readonly UnassignableRowView[];
  readonly overloaded: readonly OverloadedRowView[];
  readonly busFactor: readonly BusFactorRowView[];
  readonly bottlenecks: readonly BottleneckRowView[];
}

const PIN_REASONS: readonly UnassignedReason[] = [
  'PinnedMemberNotQualified',
  'PinnedMemberOverCapacity',
];

function reasonText(reason: UnassignedReason): string {
  switch (reason) {
    case 'NoQualifiedMember':
      return NO_QUALIFIED_MEMBER_TEXT;
    case 'InsufficientCapacity':
      return INSUFFICIENT_CAPACITY_TEXT;
    case 'PinnedMemberNotQualified':
      return 'The pinned person is not qualified';
    case 'PinnedMemberOverCapacity':
      return 'The pinned person does not have enough available hours';
  }
}

function personOf(memberId: string, name: string | null): RiskPersonView {
  return { memberId, name };
}

function taskOf(taskId: string, title: string): RiskTaskView {
  return { taskId, label: `${taskId} ${title}` };
}

function toUnassignableRow(finding: UnassignableFinding): UnassignableRowView {
  const isPin = PIN_REASONS.includes(finding.unassignedReason);
  const nearest = finding.recommendation === 'Upskill' ? finding.nearestMember : null;
  return {
    findingId: finding.findingId,
    task: taskOf(finding.taskId, finding.taskTitle),
    skillText: `${finding.skillName}, level ${String(finding.minimumProficiency)}`,
    reasonText: reasonText(finding.unassignedReason),
    recommendation: isPin ? null : finding.recommendation,
    upskill:
      nearest === null
        ? null
        : {
            person: personOf(nearest.memberId, nearest.memberName),
            text: `has ${finding.skillName} ${String(nearest.currentProficiency)} and ${String(nearest.freeHours)} h free`,
          },
    pinHint: isPin ? PIN_HINT_TEXT : null,
    noRecommendation: !isPin && finding.recommendation === null,
    narrative: finding.narrative,
    references: finding.references,
  };
}

function toOverloadedRow(finding: OverloadedFinding): OverloadedRowView {
  const hours = `${String(finding.assignedHours)} of ${String(finding.availableHours)} h`;
  return {
    findingId: finding.findingId,
    person: personOf(finding.memberId, finding.memberName),
    hoursText:
      finding.utilisationPercent === null
        ? hours
        : `${hours} · ${String(finding.utilisationPercent)} %`,
    narrative: finding.narrative,
    references: finding.references,
  };
}

function disclosureOf(
  findingId: string,
  toggleText: string,
  accessibleName: string,
  tasks: readonly RiskTaskView[],
): TaskDisclosureView | null {
  return tasks.length < MIN_TASKS_FOR_DISCLOSURE
    ? null
    : { findingId, toggleText, accessibleName, tasks };
}

function toBusFactorRow(finding: BusFactorFinding): BusFactorRowView {
  const tasks = finding.tasks.map((task) => taskOf(task.taskId, task.taskTitle));
  const toggleText = formatCount(tasks.length, 'task', 'tasks');
  const accessibleName = `${toggleText} needing ${finding.skillName}, only ${finding.memberName ?? FORMER_MEMBER_NAME}`;
  return {
    findingId: finding.findingId,
    skillText: `${finding.skillName}: only`,
    person: personOf(finding.memberId, finding.memberName),
    tasks,
    disclosure: disclosureOf(finding.findingId, toggleText, accessibleName, tasks),
    narrative: finding.narrative,
    references: finding.references,
  };
}

function peopleOf(members: readonly RiskMemberRef[]): RiskPersonView[] {
  return members.map((member) => personOf(member.memberId, member.memberName));
}

function toBottleneckRow(finding: BottleneckFinding, titles: RiskTaskTitles): BottleneckRowView {
  const single = finding.cause === 'SingleQualifiedMember';
  // The API sends dependant IDs only; a task the plan no longer has shows its ID alone.
  const dependants = finding.dependantTaskIds.map((taskId) => {
    const title = titles.get(taskId);
    return title === undefined ? { taskId, label: taskId } : taskOf(taskId, title);
  });
  const task = taskOf(finding.taskId, finding.taskTitle);
  const blocksText = `Blocks ${formatCount(dependants.length, 'task', 'tasks')}`;
  const accessibleName = `${blocksText} after ${task.label}`;
  return {
    findingId: finding.findingId,
    task,
    blocksText,
    dependants,
    disclosure: disclosureOf(finding.findingId, blocksText, accessibleName, dependants),
    causePrefix: single ? 'Only ' : '',
    people: peopleOf(finding.members),
    causeSuffix: single
      ? ' can do it'
      : finding.members.length === 1
        ? ' is overloaded'
        : ' are overloaded',
    narrative: finding.narrative,
    references: finding.references,
  };
}

/** The four groups of the version's findings, worded for the region, in the API's order. */
export function toRiskRows(risks: PlanRisks, taskTitles: RiskTaskTitles): RiskRowsView {
  return {
    unassignable: risks.unassignable.map(toUnassignableRow),
    overloaded: risks.overloaded.map(toOverloadedRow),
    busFactor: risks.busFactor.map(toBusFactorRow),
    bottlenecks: risks.bottlenecks.map((finding) => toBottleneckRow(finding, taskTitles)),
  };
}
