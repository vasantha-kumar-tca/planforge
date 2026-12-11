// Mirrors the API's plan version DTOs (plans day5a-tasks-allocator and day5b-matcher-suggestions, section 3.2).

import { type PlanningScope } from './planning.model';
import { type PlanRisks } from './risk.model';
import { type PlanPlaceholder } from './what-if.model';

/** Why a task has nobody assigned. */
export type UnassignedReason =
  | 'NoQualifiedMember'
  | 'InsufficientCapacity'
  | 'PinnedMemberNotQualified'
  | 'PinnedMemberOverCapacity';

/** Each task is exactly one of these; `SkillGap` means nobody in the pool is qualified. */
export type PlanTaskStatus = 'Assigned' | 'Unassigned' | 'SkillGap';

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
  /** The person the task is pinned to, or null when it is not pinned. The name is null for a deleted member. */
  readonly pinnedMemberId: string | null;
  readonly pinnedMemberName: string | null;
  /** The story ("S1.2") and epic ("E1") the task belongs to. */
  readonly storyId: string;
  readonly epicId: string;
  readonly status: PlanTaskStatus;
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

/** The whole plan, never filtered. Unassigned figures exclude skill gaps. */
export interface PlanTotals {
  readonly epicCount: number;
  readonly storyCount: number;
  readonly taskCount: number;
  readonly estimatedHours: number;
  readonly assignedHours: number;
  readonly unassignedHours: number;
  readonly skillGapHours: number;
  readonly unassignedTaskCount: number;
  readonly skillGapTaskCount: number;
}

/** Hours and counts over the matching tasks of an epic or story: assigned + unassigned + skill gap = estimated. */
export interface PlanRollup {
  readonly taskCount: number;
  readonly estimatedHours: number;
  readonly assignedHours: number;
  readonly unassignedHours: number;
  readonly skillGapHours: number;
  readonly unassignedTaskCount: number;
  readonly skillGapTaskCount: number;
}

/** A person on an epic or story: hours on its matching tasks and the stories they own there. */
export interface NodePerson {
  readonly memberId: string;
  readonly memberName: string | null;
  readonly assignedHours: number;
  readonly ownedStoryCount: number;
}

/** The person who owns a story; a story has no owner when none of its tasks is assigned. */
export interface StoryOwner {
  readonly memberId: string;
  readonly memberName: string | null;
  readonly storyHours: number;
}

/** `isContext`: shown only because tasks below it match the filters. `taskIds` look up `PlanVersion.tasks`. */
export interface PlanStoryNode {
  readonly storyId: string;
  readonly title: string;
  readonly description: string | null;
  readonly isContext: boolean;
  readonly owner: StoryOwner | null;
  readonly rollup: PlanRollup;
  readonly people: readonly NodePerson[];
  readonly taskIds: readonly string[];
}

export interface PlanEpicNode {
  readonly epicId: string;
  readonly title: string;
  readonly description: string | null;
  readonly isContext: boolean;
  readonly rollup: PlanRollup;
  readonly people: readonly NodePerson[];
  readonly stories: readonly PlanStoryNode[];
}

/** One bar of a chart: hours split by status. `key` is the epic ID, the layer or the skill key. */
export interface HoursSplitRow {
  readonly key: string;
  readonly label: string;
  readonly assignedHours: number;
  readonly unassignedHours: number;
  readonly skillGapHours: number;
  readonly totalHours: number;
}

/** One person's matching hours against their full available hours. */
export interface PersonLoad {
  readonly memberId: string;
  readonly memberName: string | null;
  readonly assignedHours: number;
  readonly availableHours: number;
  readonly utilisationPercent: number | null;
}

/** The four charts of the Plan tab's Charts view. */
export type PlanChartId = 'epic' | 'people' | 'layer' | 'skill';

/** The chart series, for the matching tasks. */
export interface PlanCharts {
  readonly hoursByEpic: readonly HoursSplitRow[];
  readonly peopleLoad: readonly PersonLoad[];
  readonly hoursByLayer: readonly HoursSplitRow[];
  readonly hoursBySkill: readonly HoursSplitRow[];
}

/** The filters the API applied (normalised) and how many tasks matched. */
export interface PlanFilter {
  readonly q: string | null;
  readonly assignee: string | null;
  readonly layer: string | null;
  readonly status: PlanTaskStatus | null;
  readonly matchedTaskCount: number;
}

export interface MemberOption {
  readonly memberId: string;
  readonly memberName: string | null;
}

/** The choices for the filter controls, always for the whole plan. */
export interface PlanFilterOptions {
  readonly people: readonly MemberOption[];
  readonly layers: readonly string[];
}

/** The filter query parameters of the two reads and the three writes. All optional. */
export interface PlanFilterQuery {
  readonly q?: string;
  readonly assignee?: string;
  readonly layer?: string;
  readonly status?: PlanTaskStatus;
}

/** One pin set, moved or removed by the version's pin change. A null member is "no pin". */
export interface TaskPinChange {
  readonly taskId: string;
  readonly fromMemberId: string | null;
  readonly fromMemberName: string | null;
  readonly toMemberId: string | null;
  readonly toMemberName: string | null;
}

/** An explanation of one task. `memberId` is null for a task nobody got. */
export interface AllocationExplanation {
  readonly taskId: string;
  readonly memberId: string | null;
  readonly memberName: string | null;
  readonly text: string;
  /** A C# note that an unconfirmed skill group could match the task; null when there is none. */
  readonly skillGroupingHint: string | null;
}

/** A task the matcher suggests giving, whole, to one person. `memberName` is null for a deleted member. */
export interface SuggestedPin {
  readonly taskId: string;
  readonly memberId: string;
  readonly memberName: string | null;
}

/** One person's hours before and after a suggestion. */
export interface MemberHoursChange {
  readonly memberId: string;
  readonly memberName: string | null;
  readonly fromHours: number;
  readonly toHours: number;
}

/** A task the suggestion does not pin whose person changes; `memberName` is null for a former member. */
export interface MovedTask {
  readonly taskId: string;
  readonly memberId: string;
  readonly memberName: string | null;
}

/** A suggestion C# proved fits capacity and skills. `suggestionId` is "SG1", "SG2", and so on. */
export interface AllocationSuggestion {
  readonly suggestionId: string;
  readonly reason: string;
  readonly pins: readonly SuggestedPin[];
  readonly hoursChanges: readonly MemberHoursChange[];
  readonly newlyAssignedTaskIds: readonly string[];
  readonly movedTasks: readonly MovedTask[];
}

/** Why C# refused a suggestion. */
export type RejectionReason =
  | 'UnknownTask'
  | 'UnknownMember'
  | 'MemberNotQualified'
  | 'ExceedsAvailableHours'
  | 'WouldUnassignOtherTask'
  | 'ConflictsWithUserPin'
  | 'NoChange';

/** A suggestion that failed the check. `affectedTaskId` is the task that failed; null for `NoChange`. */
export interface RejectedSuggestion {
  readonly reason: string;
  readonly rejectionReason: RejectionReason;
  readonly affectedTaskId: string | null;
  readonly pins: readonly SuggestedPin[];
}

/** `PlanCommentaryResponse`: whole-plan, never filtered. Explanations exist only when `Ready`. */
export interface PlanCommentary {
  readonly versionId: string;
  readonly status: 'NotRequested' | 'Ready';
  readonly explanations: readonly AllocationExplanation[];
  readonly suggestions: readonly AllocationSuggestion[];
  readonly rejected: readonly RejectedSuggestion[];
}

/** What the commentary region of the shown version is doing. */
export type CommentaryViewState = 'idle' | 'loading' | 'ready' | 'unavailable';

/** Why commentary is unavailable: no model is configured (retrying cannot help) or the request failed. */
export type CommentaryUnavailableReason = 'NotConfigured' | 'Failed';

/** What made a plan version. */
export type PlanVersionOrigin =
  'PlanningRun' | 'EstimateEdit' | 'PinChange' | 'AppliedSuggestion' | 'Restore' | 'WhatIf';

/** `PlanVersionResponse`: every number in it was computed by the API, none by the UI. */
export interface PlanVersion {
  readonly versionId: string;
  readonly number: number;
  readonly runId: string;
  readonly createdAt: string;
  readonly projectWeeks: number;
  readonly basedOnVersionId: string | null;
  readonly basedOnVersionNumber: number | null;
  /** True for the latest version; any other version is read-only. */
  readonly isCurrent: boolean;
  readonly origin: PlanVersionOrigin;
  readonly restoredFromVersionNumber: number | null;
  readonly scope: PlanningScope;
  readonly estimateChange: EstimateChange | null;
  /** The pin changes that made this version, or null when it was made by something else. */
  readonly pinChanges: readonly TaskPinChange[] | null;
  /** The suggestion this version applied ("SG1"), or null. */
  readonly appliedSuggestionId: string | null;
  readonly policy: AllocationPolicy;
  readonly tasks: readonly PlanTask[];
  readonly members: readonly MemberUtilisation[];
  readonly totals: PlanTotals;
  readonly epics: readonly PlanEpicNode[];
  readonly filter: PlanFilter;
  readonly filterOptions: PlanFilterOptions;
  readonly charts: PlanCharts;
  /** The version's own stored commentary: `NotRequested` until `POST commentary` has succeeded. */
  readonly commentary: PlanCommentary;
  /** The gaps and risks of this version: findings always, explanations once `reviewStatus` is `Ready`. */
  readonly risks: PlanRisks;
  /** The people a What-If change added to this version; they are not in the Resource Pool. */
  readonly placeholders: readonly PlanPlaceholder[];
}

/** `EstimateChangeRequest`: the body of POST estimate-changes. */
export interface EstimateChangeRequest {
  readonly taskId: string;
  readonly estimatedHours: number;
}

/** `PinChangeRequest`: the body of POST pin-changes. A null `memberId` unpins; a new member repins. */
export interface PinChangeRequest {
  readonly taskId: string;
  readonly memberId: string | null;
}
