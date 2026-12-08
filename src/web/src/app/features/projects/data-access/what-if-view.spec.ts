import { leaveChange, question } from '../testing/what-if.testing';
import { versionSummary } from '../testing/plan-version.testing';
import { madeByText } from './plan-version-view';
import {
  changePhrase,
  optionText,
  placeholderSkillsText,
  previewSubjectOf,
  rejectionText,
  summaryPhrase,
} from './what-if-view';
import { type WhatIfRejectionReason } from '../models/what-if.model';

describe('what-if view', () => {
  it('writes a leave with its hours', () => {
    expect(changePhrase(previewSubjectOf(leaveChange()))).toBe('Leave: Asha Rao, 80 h');
  });

  it('writes a leave in weeks when the hours are not known', () => {
    const subject = previewSubjectOf(leaveChange({ leaveHours: null, leaveWeeks: 1 }));

    expect(changePhrase(subject)).toBe('Leave: Asha Rao, 1 week');
  });

  it('writes each other kind', () => {
    const phrase = (overrides: Parameters<typeof leaveChange>[0]): string =>
      changePhrase(previewSubjectOf(leaveChange(overrides)));

    expect(phrase({ kind: 'weeklyCapacity', fromWeeklyHours: 40, toWeeklyHours: 20 })).toBe(
      'Weekly hours: Asha Rao, 40 h → 20 h a week',
    );
    expect(phrase({ kind: 'addMember' })).toBe('Add person: Asha Rao');
    expect(phrase({ kind: 'removeMember' })).toBe('Remove person: Asha Rao');
    expect(phrase({ kind: 'addPlaceholder', placeholderLabel: 'Senior Angular developer' })).toBe(
      'Add placeholder: Senior Angular developer',
    );
    expect(phrase({ kind: 'pin', taskId: 'T14' })).toBe('Pin: T14 to Asha Rao');
    expect(phrase({ kind: 'unpin', taskId: 'T14' })).toBe('Unpin: T14');
  });

  it('uses the name the user typed when nobody was matched', () => {
    const subject = previewSubjectOf(leaveChange({ memberName: null, mentionedName: 'Zed' }));

    expect(changePhrase(subject)).toBe('Leave: Zed, 80 h');
  });

  it('names the former member when a stored change has no name', () => {
    const phrase = summaryPhrase({
      kind: 'removeMember',
      memberId: 'm',
      memberName: null,
      taskId: null,
      leaveWeeks: null,
      leaveHours: null,
      fromWeeklyHours: null,
      toWeeklyHours: null,
      placeholderLabel: null,
    });

    expect(phrase).toBe('Remove person: Former member');
  });

  it('lists placeholder skills with their level', () => {
    expect(
      placeholderSkillsText([
        { skillName: 'Angular', proficiency: 4 },
        { skillName: 'SQL', proficiency: 3 },
      ]),
    ).toBe('Senior Angular, Mid SQL');
    expect(placeholderSkillsText(null)).toBe('');
  });

  it('describes a person option, with "not on this plan" only when that is true', () => {
    const [onPlan, offPlan] = question().options;

    expect(optionText(onPlan)).toBe('Ben Ortiz · 40 h a week · Angular, SQL');
    expect(optionText(offPlan)).toBe('Ben Carter · 32 h a week · Java · not on this plan');
  });

  describe('rejectionText', () => {
    const cases: readonly [WhatIfRejectionReason, string][] = [
      ['UnknownPerson', '“Asha” is not on this plan or in the Resource Pool.'],
      ['UnknownTask', 'No task matches “the login”. Use the task ID, for example T14.'],
      ['NotOnPlan', 'Asha Rao is not on this plan.'],
      ['AlreadyOnPlan', 'Asha Rao is already on this plan.'],
      ['MemberNotQualified', 'Asha Rao does not have the skill this task needs.'],
      ['ExceedsAvailableHours', 'Asha Rao does not have enough available hours for this task.'],
      ['LeaveLongerThanProject', 'The leave is longer than the project.'],
      ['TaskNotPinned', 'This task is not pinned.'],
      ['PinUnchanged', 'This task is already pinned to Asha Rao.'],
      [
        'ConflictingChanges',
        'This change conflicts with another change for the same person or task.',
      ],
      ['MissingDetail', 'Say how long the leave is, or how many hours a week.'],
    ];

    it.each(cases)('says what is wrong for %s', (reason, text) => {
      const change = leaveChange({
        status: 'rejected',
        rejectionReason: reason,
        taskMention: 'the login',
      });

      expect(rejectionText(change)).toBe(text);
    });

    it('says the weekly hours are out of range', () => {
      const change = leaveChange({ status: 'rejected', rejectionReason: 'CapacityOutOfRange' });

      expect(rejectionText(change)).toContain('Weekly hours must be between 0');
    });
  });

  describe('the Made by cell of a Rebalance version', () => {
    it('joins the change phrases', () => {
      const text = madeByText(
        versionSummary({
          origin: 'WhatIf',
          whatIfChanges: [
            {
              kind: 'leave',
              memberId: 'm',
              memberName: 'Rahul Sharma',
              taskId: null,
              leaveWeeks: 2,
              leaveHours: 80,
              fromWeeklyHours: null,
              toWeeklyHours: null,
              placeholderLabel: null,
            },
            {
              kind: 'addPlaceholder',
              memberId: null,
              memberName: null,
              taskId: null,
              leaveWeeks: null,
              leaveHours: null,
              fromWeeklyHours: null,
              toWeeklyHours: null,
              placeholderLabel: 'Senior Angular developer',
            },
          ],
        }),
      );

      expect(text).toBe(
        'Rebalance: Leave: Rahul Sharma, 80 h; Add placeholder: Senior Angular developer',
      );
    });

    it('says only "Rebalance" when no change was stored', () => {
      expect(madeByText(versionSummary({ origin: 'WhatIf' }))).toBe('Rebalance');
    });
  });
});
