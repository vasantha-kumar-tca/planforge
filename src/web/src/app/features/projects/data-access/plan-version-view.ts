import { FORMER_MEMBER_NAME } from '../../../shared/format/former-member-name';
import { type TaskAssignment } from '../models/plan.model';
import { summaryPhrase } from './what-if-view';
import {
  type RiskChange,
  type RiskChangeKind,
  type PlanVersionSummary,
  type TaskChange,
} from '../models/plan-version.model';

/** The minus is a true minus sign, so "−40 h" reads and sorts as text, not as a dash. */
const MINUS = '−';

const RISK_KIND_LABELS: Readonly<Record<RiskChangeKind, string>> = {
  unassignable: 'Unassignable',
  overloaded: 'Overloaded',
  busFactor: 'Bus factor',
  bottleneck: 'Bottleneck',
};

export const UNASSIGNED_TEXT = 'Unassigned';

export function versionLabel(number: number): string {
  return `Version ${String(number)}`;
}

function estimateEditText(version: PlanVersionSummary): string {
  const change = version.estimateChange;
  return change === null
    ? 'Estimate edit'
    : `Estimate edit: ${change.taskId} ${String(change.fromHours)} → ${String(change.toHours)} h`;
}

/** "Made by" of one row: the origin in words, with the detail that makes the version. */
export function madeByText(version: PlanVersionSummary): string {
  switch (version.origin) {
    case 'PlanningRun':
      return 'Planning run';
    case 'EstimateEdit':
      return estimateEditText(version);
    case 'PinChange':
      return `Pin change: ${version.pinChangeCount === 1 ? '1 task' : `${String(version.pinChangeCount)} tasks`}`;
    case 'AppliedSuggestion':
      return version.appliedSuggestionId === null
        ? 'Applied suggestion'
        : `Applied suggestion ${version.appliedSuggestionId}`;
    case 'WhatIf':
      return whatIfMadeByText(version);
    case 'Restore':
      return `Restored from version ${String(version.restoredFromVersionNumber ?? '')}`.trim();
  }
}

/** "+56 h", "−40 h", "0 h": the sign is a character, never only a colour. */
export function signedHours(hours: number): string {
  if (hours > 0) {
    return `+${String(hours)} h`;
  }
  return hours < 0 ? `${MINUS}${String(Math.abs(hours))} h` : '0 h';
}

/** The people on one side of a task: names, with hours when the task is split; "Unassigned" when nobody. */
export function assignmentsText(assignments: readonly TaskAssignment[]): string {
  if (assignments.length === 0) {
    return UNASSIGNED_TEXT;
  }
  return assignments
    .map((assignment) => {
      const name = assignment.memberName ?? FORMER_MEMBER_NAME;
      return assignments.length > 1 ? `${name} (${String(assignment.hours)} h)` : name;
    })
    .join(', ');
}

/** "40 → 56 h" when the estimate changed, else the hours once. */
export function taskHoursText(change: TaskChange): string {
  return change.fromEstimatedHours === change.toEstimatedHours
    ? `${String(change.toEstimatedHours)} h`
    : `${String(change.fromEstimatedHours)} → ${String(change.toEstimatedHours)} h`;
}

/** "Overloaded: Ben Ortiz", "Unassignable: T21 Search index": the kind, then what it is about. */
export function riskChangeText(change: RiskChange): string {
  return `${RISK_KIND_LABELS[change.kind]}: ${riskSubjectOf(change)}`;
}

function riskSubjectOf(change: RiskChange): string {
  if (change.taskId !== null) {
    return change.taskTitle === null ? change.taskId : `${change.taskId} ${change.taskTitle}`;
  }
  if (change.memberId !== null) {
    return change.memberName ?? FORMER_MEMBER_NAME;
  }
  return change.skillName ?? '';
}

/** "Rebalance: Leave: Rahul Sharma, 80 h; Add placeholder: Senior Angular developer". */
function whatIfMadeByText(version: PlanVersionSummary): string {
  return version.whatIfChanges.length === 0
    ? 'Rebalance'
    : `Rebalance: ${version.whatIfChanges.map((change) => summaryPhrase(change)).join('; ')}`;
}
