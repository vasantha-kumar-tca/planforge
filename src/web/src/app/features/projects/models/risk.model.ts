import { type UnassignedReason } from './plan.model';
import { type ExternalReference, type ExternalToolUsage } from './planning.model';

/** What the reviewer chose for an unassignable task, and C# checked. */
export type RiskRecommendation = 'Hire' | 'Upskill';

/** The server's own thresholds, shown in words only; the UI never compares a number with them. */
export interface RiskPolicy {
  readonly overloadThresholdPercent: number;
  readonly bottleneckMinimumDependants: number;
}

/** How many findings of each kind the version has. */
export interface RiskSummary {
  readonly unassignableCount: number;
  readonly overloadedCount: number;
  readonly busFactorCount: number;
  readonly bottleneckCount: number;
}

/** The person an Upskill recommendation names, with what the pool data says about them. */
export interface NearestMember {
  readonly memberId: string;
  readonly memberName: string | null;
  readonly currentProficiency: number;
  readonly freeHours: number;
}

/** A task nobody can take. `recommendation` is null for "No recommendation yet" and for pin reasons. */
export interface UnassignableFinding {
  readonly findingId: string;
  readonly taskId: string;
  readonly taskTitle: string;
  readonly skillName: string;
  readonly minimumProficiency: number;
  readonly unassignedReason: UnassignedReason;
  readonly recommendation: RiskRecommendation | null;
  readonly nearestMember: NearestMember | null;
  readonly narrative: string | null;
  readonly references: readonly ExternalReference[];
}

/** A person at or over the overload threshold. */
export interface OverloadedFinding {
  readonly findingId: string;
  readonly memberId: string;
  readonly memberName: string | null;
  readonly assignedHours: number;
  readonly availableHours: number;
  readonly utilisationPercent: number | null;
  readonly narrative: string | null;
  readonly references: readonly ExternalReference[];
}

/** A task a finding points at. */
export interface RiskTaskRef {
  readonly taskId: string;
  readonly taskTitle: string;
}

/** A skill that one person holds for some tasks. */
export interface BusFactorFinding {
  readonly findingId: string;
  readonly skillName: string;
  readonly memberId: string;
  readonly memberName: string | null;
  readonly tasks: readonly RiskTaskRef[];
  readonly narrative: string | null;
  readonly references: readonly ExternalReference[];
}

/** A person named by a bottleneck. */
export interface RiskMemberRef {
  readonly memberId: string;
  readonly memberName: string | null;
}

export type BottleneckCause = 'SingleQualifiedMember' | 'OverloadedAssignee';

/** A task that blocks many others. */
export interface BottleneckFinding {
  readonly findingId: string;
  readonly taskId: string;
  readonly taskTitle: string;
  readonly dependantCount: number;
  readonly dependantTaskIds: readonly string[];
  readonly cause: BottleneckCause;
  readonly members: readonly RiskMemberRef[];
  readonly narrative: string | null;
  readonly references: readonly ExternalReference[];
}

/** `PlanRisksResponse`: whole-plan, never filtered. Explanations exist only when `Ready` (or there are no findings). */
export interface PlanRisks {
  readonly versionId: string;
  readonly reviewStatus: 'NotRequested' | 'Ready';
  readonly policy: RiskPolicy;
  readonly summary: RiskSummary;
  readonly unassignable: readonly UnassignableFinding[];
  readonly overloaded: readonly OverloadedFinding[];
  readonly busFactor: readonly BusFactorFinding[];
  readonly bottlenecks: readonly BottleneckFinding[];
  /** What the reviewer did with external tools; null when nothing was recorded. */
  readonly externalTools: ExternalToolUsage | null;
  readonly citedPages: readonly ExternalReference[];
}

/** What the gaps and risks region is doing: waiting for explanations, showing them, or without them. */
export type RisksViewState = 'loading' | 'ready' | 'unavailable';

/** Why the explanations are unavailable: no model is configured (retrying cannot help) or the request failed. */
export type RisksUnavailableReason = 'NotConfigured' | 'Failed';
