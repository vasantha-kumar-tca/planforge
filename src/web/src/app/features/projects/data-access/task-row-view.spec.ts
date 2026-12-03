import { FORMER_MEMBER_NAME } from '../../../shared/format/former-member-name';
import { planTask, taskAssignment } from '../testing/planning.testing';
import { toTaskRows } from './task-row-view';

describe('toTaskRows', () => {
  it('keeps the API order and formats hours and skill', () => {
    const rows = toTaskRows([planTask(), planTask({ taskId: 'T2' })]);

    expect(rows.map((row) => row.taskId)).toEqual(['T1', 'T2']);
    expect(rows[0]).toMatchObject({ hours: '16 h', skill: 'SQL', skillLabel: 'Level 3+' });
  });

  it('labels dependencies with the id and the title of the same version', () => {
    const rows = toTaskRows([
      planTask(),
      planTask({ taskId: 'T2', title: 'API', dependsOn: ['T1'] }),
    ]);

    expect(rows[1].dependencies).toEqual(['T1 Set up the database']);
  });

  it('keeps a dependency id that has no task', () => {
    const rows = toTaskRows([planTask({ dependsOn: ['T9'] })]);

    expect(rows[0].dependencies).toEqual(['T9']);
  });

  it('marks a task with more than one assignment as split', () => {
    const split = planTask({
      assignments: [taskAssignment({ hours: 8 }), taskAssignment({ memberId: 'm2', hours: 8 })],
    });

    expect(toTaskRows([split])[0].isSplit).toBe(true);
    expect(toTaskRows([planTask()])[0].isSplit).toBe(false);
  });

  it('names a deleted member as a former member', () => {
    const row = toTaskRows([planTask({ assignments: [taskAssignment({ memberName: null })] })])[0];

    expect(row.assignments[0].text).toBe(`${FORMER_MEMBER_NAME} 16 h`);
  });

  it.each([
    ['NoQualifiedMember', 'No qualified person in the pool'],
    ['InsufficientCapacity', 'Not enough available hours'],
  ] as const)('explains the unassigned reason %s in words', (reason, words) => {
    const row = toTaskRows([planTask({ assignments: [], unassignedReason: reason })])[0];

    expect(row.unassignedText).toBe(words);
  });

  it('gives each control a label that names its task', () => {
    const row = toTaskRows([planTask()])[0];

    expect(row.editLabel).toBe('Edit estimate for T1 Set up the database');
    expect(row.saveLabel).toBe('Save estimate for T1');
    expect(row.cancelLabel).toBe('Cancel editing T1');
    expect(row.hoursLabel).toBe('Estimated hours for T1 Set up the database');
  });
});

describe('toTaskRows status and assignee', () => {
  it('shows a skill gap chip when nobody in the pool has the skill', () => {
    const row = toTaskRows([
      planTask({ assignments: [], unassignedReason: 'NoQualifiedMember' }),
    ])[0];

    expect(row.chip).toEqual({ label: 'Skill gap', tone: 'gap' });
    expect(row.assigneeText).toBe('No qualified person in the pool');
  });

  it('shows an unassigned chip when there are not enough hours', () => {
    const row = toTaskRows([
      planTask({ assignments: [], unassignedReason: 'InsufficientCapacity' }),
    ])[0];

    expect(row.chip).toEqual({ label: 'Unassigned', tone: 'gap' });
  });

  it('shows a split chip and lists each person for a split task', () => {
    const row = toTaskRows([
      planTask({
        assignments: [
          taskAssignment({ memberName: 'Anna Berg', hours: 8 }),
          taskAssignment({ memberId: 'm2', memberName: 'Ben Cole', hours: 8 }),
        ],
      }),
    ])[0];

    expect(row.chip).toEqual({ label: 'Split', tone: 'neutral' });
    expect(row.assigneeText).toBe('Anna Berg 8 h, Ben Cole 8 h');
  });

  it('shows no chip for a task with one assignee, and names the row menu', () => {
    const row = toTaskRows([planTask()])[0];

    expect(row.chip).toBeNull();
    expect(row.moreLabel).toBe('More actions for T1 Set up the database');
    expect(row.menu.map((item) => item.label)).toEqual([
      'Open details',
      'Edit estimate',
      'Pin to a person…',
    ]);
  });
});
