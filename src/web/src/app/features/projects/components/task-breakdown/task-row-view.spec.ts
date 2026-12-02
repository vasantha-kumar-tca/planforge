import { planTask, taskAssignment } from '../../testing/planning.testing';
import { FORMER_MEMBER_NAME, toTaskRows } from './task-row-view';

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
