import {
  type MemberHoursComparison,
  type PlanVersionComparison,
  type PlanVersionList,
  type PlanVersionSummary,
  type RiskChange,
  type TaskChange,
} from '../models/plan-version.model';
import { MEMBER_ANNA, MEMBER_BEN, VERSION_ID } from './plan-hierarchy.testing';

export const OLDER_VERSION_ID = '33333333-3333-3333-3333-333333333330';

export function versionSummary(overrides: Partial<PlanVersionSummary> = {}): PlanVersionSummary {
  return {
    versionId: VERSION_ID,
    number: 1,
    createdAt: '2026-12-07T13:55:00Z',
    origin: 'PlanningRun',
    isCurrent: true,
    basedOnVersionNumber: null,
    restoredFromVersionNumber: null,
    estimateChange: null,
    pinChangeCount: 0,
    appliedSuggestionId: null,
    whatIfChanges: [],
    scope: { mode: 'EntirePool', teamIds: [], teamNames: [] },
    ...overrides,
  };
}

/** Three versions, newest first: a pin change (current), an estimate edit and the planning run. */
export function versionList(): PlanVersionList {
  return {
    versions: [
      versionSummary({
        versionId: VERSION_ID,
        number: 3,
        origin: 'PinChange',
        pinChangeCount: 2,
        basedOnVersionNumber: 2,
      }),
      versionSummary({
        versionId: '33333333-3333-3333-3333-333333333332',
        number: 2,
        origin: 'EstimateEdit',
        isCurrent: false,
        basedOnVersionNumber: 1,
        estimateChange: { taskId: 'T14', fromHours: 40, toHours: 56 },
      }),
      versionSummary({ versionId: OLDER_VERSION_ID, number: 1, isCurrent: false }),
    ],
  };
}

export function taskChange(overrides: Partial<TaskChange> = {}): TaskChange {
  return {
    taskId: 'T14',
    title: 'Payment gateway',
    fromEstimatedHours: 40,
    toEstimatedHours: 56,
    fromAssignments: [{ memberId: MEMBER_ANNA, memberName: 'Asha Rao', hours: 40 }],
    toAssignments: [{ memberId: MEMBER_BEN, memberName: 'Ben Ortiz', hours: 56 }],
    ...overrides,
  };
}

export function memberHours(overrides: Partial<MemberHoursComparison> = {}): MemberHoursComparison {
  return {
    memberId: MEMBER_ANNA,
    memberName: 'Asha Rao',
    fromAssignedHours: 250,
    toAssignedHours: 210,
    differenceHours: -40,
    ...overrides,
  };
}

export function riskChange(overrides: Partial<RiskChange> = {}): RiskChange {
  return {
    kind: 'overloaded',
    taskId: null,
    taskTitle: null,
    memberId: MEMBER_BEN,
    memberName: 'Ben Ortiz',
    skillName: null,
    ...overrides,
  };
}

export function versionComparison(
  overrides: Partial<PlanVersionComparison> = {},
): PlanVersionComparison {
  return {
    fromVersionId: OLDER_VERSION_ID,
    fromNumber: 1,
    toVersionId: VERSION_ID,
    toNumber: 3,
    tasks: [taskChange()],
    members: [
      memberHours(),
      memberHours({
        memberId: MEMBER_BEN,
        memberName: 'Ben Ortiz',
        fromAssignedHours: 120,
        toAssignedHours: 176,
        differenceHours: 56,
      }),
    ],
    risksAdded: [riskChange()],
    risksRemoved: [
      riskChange({
        kind: 'unassignable',
        taskId: 'T21',
        taskTitle: 'Search index',
        memberId: null,
        memberName: null,
      }),
    ],
    ...overrides,
  };
}
