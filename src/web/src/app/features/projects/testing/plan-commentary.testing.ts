import { type AllocationSuggestion, type PlanCommentary } from '../models/plan.model';
import { MEMBER_ANNA, MEMBER_BEN, VERSION_ID } from './plan-hierarchy.testing';

/** The commentary of a version nobody has asked for yet. */
export function notRequestedCommentary(versionId = VERSION_ID): PlanCommentary {
  return { versionId, status: 'NotRequested', explanations: [], suggestions: [], rejected: [] };
}

export function allocationSuggestion(
  overrides: Partial<AllocationSuggestion> = {},
): AllocationSuggestion {
  return {
    suggestionId: 'SG1',
    reason: 'Ben can take T1 so Anna has room for T2.',
    pins: [{ taskId: 'T1', memberId: MEMBER_BEN, memberName: 'Ben Cole' }],
    hoursChanges: [
      { memberId: MEMBER_ANNA, memberName: 'Anna Berg', fromHours: 36, toHours: 20 },
      { memberId: MEMBER_BEN, memberName: 'Ben Cole', fromHours: 8, toHours: 24 },
    ],
    newlyAssignedTaskIds: ['T3'],
    movedTasks: [],
    ...overrides,
  };
}

/** Ready commentary of `planVersion()`: two explanations, one suggestion, one rejected. */
export function readyCommentary(overrides: Partial<PlanCommentary> = {}): PlanCommentary {
  return {
    versionId: VERSION_ID,
    status: 'Ready',
    explanations: [
      {
        taskId: 'T1',
        memberId: MEMBER_ANNA,
        memberName: 'Anna Berg',
        text: 'Anna knows SQL.',
        skillGroupingHint: null,
      },
      {
        taskId: 'T3',
        memberId: null,
        memberName: null,
        text: 'Nobody has Angular.',
        skillGroupingHint: null,
      },
    ],
    suggestions: [allocationSuggestion()],
    rejected: [
      {
        reason: 'Ben could take T2 to free Anna.',
        rejectionReason: 'MemberNotQualified',
        affectedTaskId: 'T2',
        pins: [{ taskId: 'T2', memberId: MEMBER_BEN, memberName: 'Ben Cole' }],
      },
    ],
    ...overrides,
  };
}
