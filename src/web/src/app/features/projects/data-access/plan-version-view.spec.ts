import { FORMER_MEMBER_NAME } from '../../../shared/format/former-member-name';
import { MEMBER_ANNA } from '../testing/plan-hierarchy.testing';
import { riskChange, taskChange, versionSummary } from '../testing/plan-version.testing';
import {
  UNASSIGNED_TEXT,
  assignmentsText,
  madeByText,
  riskChangeText,
  signedHours,
  taskHoursText,
  versionLabel,
} from './plan-version-view';

describe('plan version view', () => {
  it('labels a version', () => {
    expect(versionLabel(4)).toBe('Version 4');
  });

  describe('madeByText', () => {
    it.each([
      [versionSummary({ origin: 'PlanningRun' }), 'Planning run'],
      [
        versionSummary({
          origin: 'EstimateEdit',
          estimateChange: { taskId: 'T14', fromHours: 40, toHours: 56 },
        }),
        'Estimate edit: T14 40 → 56 h',
      ],
      [versionSummary({ origin: 'EstimateEdit' }), 'Estimate edit'],
      [versionSummary({ origin: 'PinChange', pinChangeCount: 1 }), 'Pin change: 1 task'],
      [versionSummary({ origin: 'PinChange', pinChangeCount: 3 }), 'Pin change: 3 tasks'],
      [
        versionSummary({ origin: 'AppliedSuggestion', appliedSuggestionId: 's1' }),
        'Applied suggestion s1',
      ],
      [versionSummary({ origin: 'AppliedSuggestion' }), 'Applied suggestion'],
      [
        versionSummary({ origin: 'Restore', restoredFromVersionNumber: 1 }),
        'Restored from version 1',
      ],
    ])('describes %#', (version, expected) => {
      expect(madeByText(version)).toBe(expected);
    });
  });

  it('writes hours with a sign that is a character', () => {
    expect(signedHours(56)).toBe('+56 h');
    expect(signedHours(-40)).toBe('−40 h');
    expect(signedHours(0)).toBe('0 h');
  });

  describe('assignmentsText', () => {
    it('says Unassigned for nobody', () => {
      expect(assignmentsText([])).toBe(UNASSIGNED_TEXT);
    });

    it('names one person without hours', () => {
      expect(assignmentsText([{ memberId: MEMBER_ANNA, memberName: 'Asha Rao', hours: 40 }])).toBe(
        'Asha Rao',
      );
    });

    it('adds hours when the task is split and names a removed person', () => {
      expect(
        assignmentsText([
          { memberId: MEMBER_ANNA, memberName: 'Asha Rao', hours: 20 },
          { memberId: 'gone', memberName: null, hours: 10 },
        ]),
      ).toBe(`Asha Rao (20 h), ${FORMER_MEMBER_NAME} (10 h)`);
    });
  });

  it('shows hours once when unchanged and as a change otherwise', () => {
    expect(taskHoursText(taskChange())).toBe('40 → 56 h');
    expect(taskHoursText(taskChange({ fromEstimatedHours: 8, toEstimatedHours: 8 }))).toBe('8 h');
  });

  describe('riskChangeText', () => {
    it('names the task', () => {
      expect(
        riskChangeText(
          riskChange({ kind: 'unassignable', taskId: 'T21', taskTitle: 'Search index' }),
        ),
      ).toBe('Unassignable: T21 Search index');
      expect(
        riskChangeText(riskChange({ kind: 'bottleneck', taskId: 'T21', taskTitle: null })),
      ).toBe('Bottleneck: T21');
    });

    it('names the person, or a former member', () => {
      expect(riskChangeText(riskChange())).toBe('Overloaded: Ben Ortiz');
      expect(riskChangeText(riskChange({ memberName: null }))).toBe(
        `Overloaded: ${FORMER_MEMBER_NAME}`,
      );
    });

    it('names the skill', () => {
      expect(
        riskChangeText(
          riskChange({ kind: 'busFactor', memberId: null, memberName: null, skillName: 'Go' }),
        ),
      ).toBe('Bus factor: Go');
    });
  });
});
