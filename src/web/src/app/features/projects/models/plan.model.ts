// Mirrors the API's plan version DTOs (plan day5a-tasks-allocator, section 3.2).

/** Why a task has nobody assigned. */
export type UnassignedReason = 'NoQualifiedMember' | 'InsufficientCapacity';

/** The rule C# used to allocate; stored with each version so a recompute is reproducible. */
export interface AllocationPolicy {
  readonly capacityCeiling: number;
  readonly minimumSplitHours: number;
  readonly maxTaskHours: number;
}

/** The one edit that made this version: the previous estimate and the new one. */
export interface EstimateChange {
  readonly taskId: string;
  readonly fromHours: number;
  readonly toHours: number;
}

/** One person's share of a task. `memberName` is null for a member deleted since. */
export interface TaskAssignment {
  readonly memberId: string;
  readonly memberName: string | null;
  readonly hours: number;
}

/**
 * A technical task. A task is split when it has more than one assignment; it is unassigned when
 * `unassignedReason` is set. `dependsOn` holds task IDs of the same version.
 */
export interface PlanTask {
  readonly taskId: string;
  readonly title: string;
  readonly layer: string;
  readonly skillName: string;
  readonly minimumProficiency: number;
  readonly estimatedHours: number;
  readonly dependsOn: readonly string[];
  readonly assignments: readonly TaskAssignment[];
  readonly unassignedReason: UnassignedReason | null;
}

/** One person's capacity and load. `utilisationPercent` is null when `availableHours` is 0. */
export interface MemberUtilisation {
  readonly memberId: string;
  readonly memberName: string | null;
  readonly weeklyCapacity: number;
  readonly leaveHours: number;
  readonly availableHours: number;
  readonly assignedHours: number;
  readonly utilisationPercent: number | null;
}

export interface PlanTotals {
  readonly estimatedHours: number;
  readonly assignedHours: number;
  readonly unassignedHours: number;
  readonly unassignedTaskCount: number;
  readonly skillGapTaskCount: number;
}

/** `PlanVersionResponse`: every number in it was computed by the API, none by the UI. */
export interface PlanVersion {
  readonly versionId: string;
  readonly number: number;
  readonly runId: string;
  readonly createdAt: string;
  readonly projectWeeks: number;
  readonly basedOnVersionId: string | null;
  readonly basedOnVersionNumber: number | null;
  readonly estimateChange: EstimateChange | null;
  readonly policy: AllocationPolicy;
  readonly tasks: readonly PlanTask[];
  readonly members: readonly MemberUtilisation[];
  readonly totals: PlanTotals;
}

/** `EstimateChangeRequest`: the body of POST estimate-changes. */
export interface EstimateChangeRequest {
  readonly taskId: string;
  readonly estimatedHours: number;
}
