import { planEpicNode, planRollup, planStoryNode } from '../testing/plan-hierarchy.testing';
import { planTask, planVersion } from '../testing/planning.testing';
import { toTreeRows, type IsExpanded, type TreeRowView } from './plan-tree-rows';

const ALL_OPEN: IsExpanded = () => true;
const EPICS_OPEN: IsExpanded = (_key, kind) => kind === 'epic';

describe('toTreeRows', () => {
  const plan = planVersion();

  function rowsFor(isExpanded: IsExpanded): TreeRowView[] {
    return toTreeRows(plan.epics, plan.tasks, isExpanded);
  }

  it('lists every row of an open tree in the API order', () => {
    expect(rowsFor(ALL_OPEN).map((row) => `${String(row.level)}:${row.key}`)).toEqual([
      '1:E1',
      '2:S1.1',
      '3:T1',
      '2:S1.2',
      '3:T2',
      '1:E2',
      '2:S2.1',
      '3:T3',
    ]);
  });

  it('leaves out the children of a closed row', () => {
    expect(rowsFor(EPICS_OPEN).map((row) => row.key)).toEqual(['E1', 'S1.1', 'S1.2', 'E2', 'S2.1']);
    expect(rowsFor(() => false).map((row) => row.key)).toEqual(['E1', 'E2']);
  });

  it('gives each row its place among its siblings for the screen reader', () => {
    const rows = rowsFor(ALL_OPEN);
    const place = (key: string): unknown[] => {
      const row = rows.find((candidate) => candidate.key === key);
      return [row?.parentKey, row?.position, row?.setSize];
    };

    expect(place('E2')).toEqual([null, 2, 2]);
    expect(place('S1.2')).toEqual(['E1', 2, 2]);
    expect(place('T1')).toEqual(['S1.1', 1, 1]);
  });

  it('marks what can open and what is open, with the label that says what a click does', () => {
    const rows = rowsFor(EPICS_OPEN);
    const epic = rows[0];
    const story = rows[1];

    expect([epic.expandable, epic.expanded, epic.chevronLabel]).toEqual([
      true,
      true,
      'Collapse E1 Foundations',
    ]);
    expect([story.expandable, story.expanded, story.chevronLabel]).toEqual([
      true,
      false,
      'Expand S1.1 Data model',
    ]);
  });

  it('prints the roll-ups of epics and stories as the API sent them', () => {
    const [epic, story] = rowsFor(EPICS_OPEN);

    expect([epic.taskCount, epic.hours]).toEqual(['2', '36 h']);
    expect([story.taskCount, story.hours]).toEqual(['1', '16 h']);
  });

  it('names the people of an epic and the owner of a story', () => {
    const rows = rowsFor(EPICS_OPEN);

    expect(rows[0].people).toBe('Anna Berg, Ben Cole');
    expect(rows[1].people).toBe('Owner · Anna Berg');
    expect(rows.find((row) => row.key === 'S2.1')?.people).toBe('No owner');
  });

  it('calls a deleted person a former member', () => {
    const epics = [
      planEpicNode({
        people: [{ memberId: 'm', memberName: null, assignedHours: 1, ownedStoryCount: 0 }],
        stories: [planStoryNode({ owner: { memberId: 'm', memberName: null, storyHours: 1 } })],
      }),
    ];

    const rows = toTreeRows(epics, plan.tasks, EPICS_OPEN);

    expect(rows[0].people).toBe('Former member');
    expect(rows[1].people).toBe('Owner · Former member');
  });

  it('shows how many tasks of a node nobody could take', () => {
    const rows = rowsFor(EPICS_OPEN);

    expect(rows.find((row) => row.key === 'E1')?.chip).toBeNull();
    expect(rows.find((row) => row.key === 'E2')?.chip).toEqual({
      label: '1 skill gap',
      tone: 'gap',
    });
  });

  it('puts both kinds of gap in one chip', () => {
    const epics = [
      planEpicNode({
        rollup: planRollup({ skillGapTaskCount: 2, unassignedTaskCount: 1 }),
        stories: [],
      }),
    ];

    expect(toTreeRows(epics, [], ALL_OPEN)[0].chip?.label).toBe('2 skill gaps, 1 unassigned');
  });

  it('carries the context flag of a node shown only for its matching tasks', () => {
    const epics = [planEpicNode({ isContext: true, stories: [] })];

    expect(toTreeRows(epics, [], ALL_OPEN)[0].isContext).toBe(true);
  });

  it('gives a task row its task, its menu and no chevron', () => {
    const task = rowsFor(ALL_OPEN).find((row) => row.key === 'T2');

    expect(task?.kind).toBe('task');
    expect(task?.expandable).toBe(false);
    expect(task?.task?.taskId).toBe('T2');
    expect(task?.menu.map((item) => item.id)).toEqual(['open', 'edit', 'pin']);
  });

  it('gives an epic or story row a menu without an edit and no task', () => {
    const epic = rowsFor(ALL_OPEN)[0];

    expect(epic.task).toBeNull();
    expect(epic.menu.map((item) => item.id)).toEqual(['open']);
  });

  it('skips a task id the plan does not have', () => {
    const epics = [planEpicNode({ stories: [planStoryNode({ taskIds: ['T1', 'T404'] })] })];

    const rows = toTreeRows(epics, [planTask()], ALL_OPEN);

    expect(rows.map((row) => row.key)).toEqual(['E1', 'S1.1', 'T1']);
    expect(rows[2].setSize).toBe(1);
  });
});
