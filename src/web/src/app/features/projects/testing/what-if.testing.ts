import {
  type WhatIfChange,
  type WhatIfChangeRequest,
  type WhatIfPreview,
  type WhatIfQuestion,
} from '../models/what-if.model';
import { MEMBER_ANNA, MEMBER_BEN, VERSION_ID } from './plan-hierarchy.testing';

export function leaveRequest(overrides: Partial<WhatIfChangeRequest> = {}): WhatIfChangeRequest {
  return {
    kind: 'leave',
    memberId: MEMBER_ANNA,
    leaveWeeks: 2,
    leaveHours: null,
    weeklyHours: null,
    taskId: null,
    placeholderLabel: null,
    placeholderSkills: null,
    mentionedName: 'Asha',
    taskMention: null,
    ...overrides,
  };
}

/** A ready leave of 80 hours for Asha Rao. */
export function leaveChange(overrides: Partial<WhatIfChange> = {}): WhatIfChange {
  return {
    index: 0,
    kind: 'leave',
    status: 'ready',
    request: leaveRequest(),
    memberId: MEMBER_ANNA,
    memberName: 'Asha Rao',
    mentionedName: 'Asha',
    taskId: null,
    taskTitle: null,
    taskMention: null,
    leaveWeeks: 2,
    leaveHours: 80,
    fromWeeklyHours: null,
    toWeeklyHours: null,
    placeholderLabel: null,
    placeholderSkills: null,
    rejectionReason: null,
    ...overrides,
  };
}

export function preview(overrides: Partial<WhatIfPreview> = {}): WhatIfPreview {
  return {
    basedOnVersionId: VERSION_ID,
    basedOnVersionNumber: 3,
    changes: [leaveChange()],
    questions: [],
    hasUnrecognisedText: false,
    canApply: true,
    impact: {
      memberHours: [
        {
          memberId: MEMBER_ANNA,
          memberName: 'Asha Rao',
          isPlaceholder: false,
          fromHours: 288,
          toHours: 224,
        },
      ],
      newlyUnassignedTasks: [],
    },
    ...overrides,
  };
}

/** Two people called Ben: the chat must ask which one. */
export function question(overrides: Partial<WhatIfQuestion> = {}): WhatIfQuestion {
  return {
    changeIndex: 0,
    mentionedName: 'Ben',
    options: [
      {
        memberId: MEMBER_BEN,
        name: 'Ben Ortiz',
        weeklyHours: 40,
        skills: ['Angular', 'SQL'],
        onPlan: true,
      },
      {
        memberId: MEMBER_ANNA,
        name: 'Ben Carter',
        weeklyHours: 32,
        skills: ['Java'],
        onPlan: false,
      },
    ],
    ...overrides,
  };
}

/** The preview of a message that names two people called Ben. */
export function previewWithQuestion(): WhatIfPreview {
  return preview({
    changes: [
      leaveChange({
        status: 'needsChoice',
        memberId: null,
        memberName: null,
        mentionedName: 'Ben',
      }),
    ],
    questions: [question()],
    canApply: false,
    impact: null,
  });
}
