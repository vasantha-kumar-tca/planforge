// Mirrors the API's What-If DTOs (plan day7b-what-if-chat, section 3.2). Every check and number
// comes from the API; the UI only shows them.

export type WhatIfChangeKind =
  'leave' | 'weeklyCapacity' | 'addMember' | 'addPlaceholder' | 'removeMember' | 'pin' | 'unpin';

export type WhatIfChangeStatus = 'ready' | 'rejected' | 'needsChoice';

export type WhatIfRejectionReason =
  | 'UnknownPerson'
  | 'UnknownTask'
  | 'NotOnPlan'
  | 'AlreadyOnPlan'
  | 'MemberNotQualified'
  | 'ExceedsAvailableHours'
  | 'LeaveLongerThanProject'
  | 'CapacityOutOfRange'
  | 'TaskNotPinned'
  | 'PinUnchanged'
  | 'ConflictingChanges'
  | 'MissingDetail';

/** `WhatIfPlaceholderSkillRequest`: one skill of a placeholder, proficiency 2 junior, 3 mid, 4 senior. */
export interface WhatIfPlaceholderSkill {
  readonly skillName: string;
  readonly proficiency: number;
}

/** `WhatIfChangeRequest`: one change as the check and apply calls take it. */
export interface WhatIfChangeRequest {
  readonly kind: WhatIfChangeKind;
  readonly memberId: string | null;
  readonly leaveWeeks: number | null;
  readonly leaveHours: number | null;
  readonly weeklyHours: number | null;
  readonly taskId: string | null;
  readonly placeholderLabel: string | null;
  readonly placeholderSkills: readonly WhatIfPlaceholderSkill[] | null;
  /** The words the user wrote, sent back as received so a check can ask again or reject an unknown name. */
  readonly mentionedName: string | null;
  readonly taskMention: string | null;
}

/** `WhatIfChangeResponse`: one change of a preview, with its status and, when rejected, why. */
export interface WhatIfChange {
  readonly index: number;
  readonly kind: WhatIfChangeKind;
  readonly status: WhatIfChangeStatus;
  readonly request: WhatIfChangeRequest;
  readonly memberId: string | null;
  readonly memberName: string | null;
  readonly mentionedName: string | null;
  readonly taskId: string | null;
  readonly taskTitle: string | null;
  readonly taskMention: string | null;
  readonly leaveWeeks: number | null;
  readonly leaveHours: number | null;
  readonly fromWeeklyHours: number | null;
  readonly toWeeklyHours: number | null;
  readonly placeholderLabel: string | null;
  readonly placeholderSkills: readonly WhatIfPlaceholderSkill[] | null;
  readonly rejectionReason: WhatIfRejectionReason | null;
}

/** One person the chat can ask the user to choose. */
export interface WhatIfQuestionOption {
  readonly memberId: string;
  readonly name: string;
  readonly weeklyHours: number;
  readonly skills: readonly string[];
  readonly onPlan: boolean;
}

/** `WhatIfQuestionResponse`: a name that matches more than one person. */
export interface WhatIfQuestion {
  readonly changeIndex: number;
  readonly mentionedName: string;
  readonly options: readonly WhatIfQuestionOption[];
}

export interface WhatIfMemberHours {
  readonly memberId: string;
  readonly memberName: string | null;
  readonly isPlaceholder: boolean;
  readonly fromHours: number;
  readonly toHours: number;
}

export interface WhatIfUnassignedTask {
  readonly taskId: string;
  readonly title: string;
  readonly reason: string;
}

/** `WhatIfImpactResponse`: what the ready changes do to the plan, computed by the API. */
export interface WhatIfImpact {
  readonly memberHours: readonly WhatIfMemberHours[];
  readonly newlyUnassignedTasks: readonly WhatIfUnassignedTask[];
}

/** `WhatIfPreviewResponse`: the answer of parse and check. `canApply` is the API's decision. */
export interface WhatIfPreview {
  readonly basedOnVersionId: string;
  readonly basedOnVersionNumber: number;
  readonly changes: readonly WhatIfChange[];
  readonly questions: readonly WhatIfQuestion[];
  readonly hasUnrecognisedText: boolean;
  readonly canApply: boolean;
  readonly impact: WhatIfImpact | null;
}

/** `WhatIfChangeSummary`: one change of a What-If version, as the versions list shows it. */
export interface WhatIfChangeSummary {
  readonly kind: WhatIfChangeKind;
  readonly memberId: string | null;
  readonly memberName: string | null;
  readonly taskId: string | null;
  readonly leaveWeeks: number | null;
  readonly leaveHours: number | null;
  readonly fromWeeklyHours: number | null;
  readonly toWeeklyHours: number | null;
  readonly placeholderLabel: string | null;
}

/** `PlanPlaceholderResponse`: a person a What-If change added to this version only. */
export interface PlanPlaceholder {
  readonly memberId: string;
  readonly label: string;
  readonly weeklyCapacity: number;
  readonly skills: readonly string[];
}

/** The body of POST parse. */
export interface WhatIfMessageRequest {
  readonly message: string;
}

/** The body of POST check and apply. */
export interface WhatIfChangesRequest {
  readonly changes: readonly WhatIfChangeRequest[];
}
