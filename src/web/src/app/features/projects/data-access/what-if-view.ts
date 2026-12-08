import { FORMER_MEMBER_NAME } from '../../../shared/format/former-member-name';
import {
  type WhatIfChange,
  type WhatIfChangeKind,
  type WhatIfChangeSummary,
  type WhatIfPlaceholderSkill,
  type WhatIfQuestionOption,
  type WhatIfRejectionReason,
} from '../models/what-if.model';

/** The word that names each kind of change, in the preview and in the versions list. */
const KIND_LABELS: Readonly<Record<WhatIfChangeKind, string>> = {
  leave: 'Leave',
  weeklyCapacity: 'Weekly hours',
  addMember: 'Add person',
  addPlaceholder: 'Add placeholder',
  removeMember: 'Remove person',
  pin: 'Pin',
  unpin: 'Unpin',
};

export function kindLabel(kind: WhatIfChangeKind): string {
  return KIND_LABELS[kind];
}

/** The proficiency numbers the parser uses, as words. */
const PROFICIENCY_WORDS: Readonly<Record<number, string>> = {
  2: 'Junior',
  3: 'Mid',
  4: 'Senior',
};

/** What a change is about, in words: the person, the task or the placeholder label. */
export interface ChangeSubject {
  readonly memberName: string | null;
  readonly taskId: string | null;
  readonly placeholderLabel: string | null;
  readonly leaveWeeks: number | null;
  readonly leaveHours: number | null;
  readonly fromWeeklyHours: number | null;
  readonly toWeeklyHours: number | null;
  readonly kind: WhatIfChangeKind;
}

function hoursText(hours: number | null): string {
  return hours === null ? '' : `${String(hours)} h`;
}

function leaveText(change: ChangeSubject): string {
  if (change.leaveHours !== null) {
    return hoursText(change.leaveHours);
  }
  if (change.leaveWeeks !== null) {
    return `${String(change.leaveWeeks)} ${change.leaveWeeks === 1 ? 'week' : 'weeks'}`;
  }
  return '';
}

const DETAIL_TEXT: Readonly<
  Record<WhatIfChangeKind, (change: ChangeSubject, name: string) => string>
> = {
  leave: (change, name) => `${name}, ${leaveText(change)}`,
  weeklyCapacity: (change, name) =>
    `${name}, ${hoursText(change.fromWeeklyHours)} → ${hoursText(change.toWeeklyHours)} a week`,
  addMember: (_change, name) => name,
  removeMember: (_change, name) => name,
  addPlaceholder: (change) => change.placeholderLabel ?? '',
  pin: (change, name) => `${change.taskId ?? ''} to ${name}`,
  unpin: (change) => change.taskId ?? '',
};

/** The detail after the kind label, for example "Rahul Sharma, 80 h" or "T14 to Asha Rao". */
export function changeDetailText(change: ChangeSubject): string {
  return DETAIL_TEXT[change.kind](change, change.memberName ?? FORMER_MEMBER_NAME);
}

/** "Leave: Rahul Sharma, 80 h": the kind, then its detail. */
export function changePhrase(change: ChangeSubject): string {
  return `${kindLabel(change.kind)}: ${changeDetailText(change)}`;
}

/** A stored change of a What-If version, as one phrase of the "Made by" cell. */
export function summaryPhrase(change: WhatIfChangeSummary): string {
  return changePhrase(change);
}

/** The person a preview change is about: the matched name, else the name the user typed. */
export function previewSubjectOf(change: WhatIfChange): ChangeSubject {
  return {
    kind: change.kind,
    memberName: change.memberName ?? change.mentionedName,
    taskId: change.taskId,
    placeholderLabel: change.placeholderLabel,
    leaveWeeks: change.leaveWeeks,
    leaveHours: change.leaveHours,
    fromWeeklyHours: change.fromWeeklyHours,
    toWeeklyHours: change.toWeeklyHours,
  };
}

/** The skills of a placeholder, "Senior Angular, Mid SQL". */
export function placeholderSkillsText(skills: readonly WhatIfPlaceholderSkill[] | null): string {
  return (skills ?? [])
    .map((skill) => `${PROFICIENCY_WORDS[skill.proficiency] ?? ''} ${skill.skillName}`.trim())
    .join(', ');
}

const REJECTION_TEXT: Readonly<
  Record<WhatIfRejectionReason, (change: WhatIfChange, name: string) => string>
> = {
  UnknownPerson: (change) =>
    `“${change.mentionedName ?? ''}” is not on this plan or in the Resource Pool.`,
  UnknownTask: (change) =>
    `No task matches “${change.taskMention ?? ''}”. Use the task ID, for example T14.`,
  NotOnPlan: (_change, name) => `${name} is not on this plan.`,
  AlreadyOnPlan: (_change, name) => `${name} is already on this plan.`,
  MemberNotQualified: (_change, name) => `${name} does not have the skill this task needs.`,
  ExceedsAvailableHours: (_change, name) =>
    `${name} does not have enough available hours for this task.`,
  LeaveLongerThanProject: () => 'The leave is longer than the project.',
  CapacityOutOfRange: () => 'Weekly hours must be between 0 and the most the Resource Pool allows.',
  TaskNotPinned: () => 'This task is not pinned.',
  PinUnchanged: (_change, name) => `This task is already pinned to ${name}.`,
  ConflictingChanges: () =>
    'This change conflicts with another change for the same person or task.',
  MissingDetail: () => 'Say how long the leave is, or how many hours a week.',
};

/** Why a change cannot be made, in one sentence that says what to do (docs/ux/what-if-chat.md, 5.4). */
export function rejectionText(change: WhatIfChange): string {
  const reason: WhatIfRejectionReason = change.rejectionReason ?? 'MissingDetail';
  const name = change.memberName ?? change.mentionedName ?? FORMER_MEMBER_NAME;
  return REJECTION_TEXT[reason](change, name);
}

/** "Rahul Sharma · 40 h a week · Angular, SQL · not on this plan". */
export function optionText(option: WhatIfQuestionOption): string {
  const parts = [`${option.name} · ${String(option.weeklyHours)} h a week`];
  if (option.skills.length > 0) {
    parts.push(option.skills.join(', '));
  }
  if (!option.onPlan) {
    parts.push('not on this plan');
  }
  return parts.join(' · ');
}
