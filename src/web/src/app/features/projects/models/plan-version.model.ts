// Mirrors the API's plan version history DTOs (plans day7a-plan-versions, section 3).

import { type PlanningScope } from './planning.model';
import { type EstimateChange, type PlanVersionOrigin, type TaskAssignment } from './plan.model';
import { type WhatIfChangeSummary } from './what-if.model';

/** `PlanVersionSummaryResponse`: one row of the versions list. */
export interface PlanVersionSummary {
  readonly versionId: string;
  readonly number: number;
  readonly createdAt: string;
  readonly origin: PlanVersionOrigin;
  readonly isCurrent: boolean;
  readonly basedOnVersionNumber: number | null;
  readonly restoredFromVersionNumber: number | null;
  readonly estimateChange: EstimateChange | null;
  readonly pinChangeCount: number;
  readonly appliedSuggestionId: string | null;
  /** The changes of a What-If version; empty for any other origin. */
  readonly whatIfChanges: readonly WhatIfChangeSummary[];
  readonly scope: PlanningScope;
}

/** `PlanVersionListResponse`: newest first; empty when the project has no plan. */
export interface PlanVersionList {
  readonly versions: readonly PlanVersionSummary[];
}

/** A task whose estimate or assignments differ between two versions. A missing side has 0 hours and no assignments. */
export interface TaskChange {
  readonly taskId: string;
  readonly title: string;
  readonly fromEstimatedHours: number;
  readonly toEstimatedHours: number;
  readonly fromAssignments: readonly TaskAssignment[];
  readonly toAssignments: readonly TaskAssignment[];
}

/** One person's hours in both versions; `differenceHours` is after minus before. The name is null for a removed person. */
export interface MemberHoursComparison {
  readonly memberId: string;
  readonly memberName: string | null;
  readonly fromAssignedHours: number;
  readonly toAssignedHours: number;
  readonly differenceHours: number;
}

export type RiskChangeKind = 'unassignable' | 'overloaded' | 'busFactor' | 'bottleneck';

/** A gap or risk that appears in only one of the two versions. */
export interface RiskChange {
  readonly kind: RiskChangeKind;
  readonly taskId: string | null;
  readonly taskTitle: string | null;
  readonly memberId: string | null;
  readonly memberName: string | null;
  readonly skillName: string | null;
}

/** `PlanVersionComparisonResponse`: every difference was computed by the API. */
export interface PlanVersionComparison {
  readonly fromVersionId: string;
  readonly fromNumber: number;
  readonly toVersionId: string;
  readonly toNumber: number;
  readonly tasks: readonly TaskChange[];
  readonly members: readonly MemberHoursComparison[];
  readonly risksAdded: readonly RiskChange[];
  readonly risksRemoved: readonly RiskChange[];
}

/** The body of POST restore: the version the user believes is the latest. */
export interface RestoreVersionRequest {
  readonly currentVersionId: string;
}
