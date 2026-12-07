import {
  type HoursSplitRow,
  type NodePerson,
  type PlanEpicNode,
  type PlanFilter,
  type PlanRollup,
  type PlanStoryNode,
  type PlanTotals,
  type PlanVersion,
} from '../models/plan.model';

export const VERSION_ID = '33333333-3333-3333-3333-333333333333';
export const MEMBER_ANNA = '44444444-4444-4444-4444-444444444441';
export const MEMBER_BEN = '44444444-4444-4444-4444-444444444442';

export function planRollup(overrides: Partial<PlanRollup> = {}): PlanRollup {
  return {
    taskCount: 1,
    estimatedHours: 16,
    assignedHours: 16,
    unassignedHours: 0,
    skillGapHours: 0,
    unassignedTaskCount: 0,
    skillGapTaskCount: 0,
    ...overrides,
  };
}

export function nodePerson(overrides: Partial<NodePerson> = {}): NodePerson {
  return {
    memberId: MEMBER_ANNA,
    memberName: 'Anna Berg',
    assignedHours: 16,
    ownedStoryCount: 1,
    ...overrides,
  };
}

export function planStoryNode(overrides: Partial<PlanStoryNode> = {}): PlanStoryNode {
  return {
    storyId: 'S1.1',
    title: 'Data model',
    description: null,
    isContext: false,
    owner: { memberId: MEMBER_ANNA, memberName: 'Anna Berg', storyHours: 16 },
    rollup: planRollup(),
    people: [nodePerson()],
    taskIds: ['T1'],
    ...overrides,
  };
}

export function planEpicNode(overrides: Partial<PlanEpicNode> = {}): PlanEpicNode {
  return {
    epicId: 'E1',
    title: 'Foundations',
    description: null,
    isContext: false,
    rollup: planRollup(),
    people: [nodePerson()],
    stories: [planStoryNode()],
    ...overrides,
  };
}

/** The whole plan of `planVersion()`: two epics, three stories, three tasks, one skill gap. */
export function planTotals(overrides: Partial<PlanTotals> = {}): PlanTotals {
  return {
    epicCount: 2,
    storyCount: 3,
    taskCount: 3,
    estimatedHours: 46,
    assignedHours: 36,
    unassignedHours: 0,
    skillGapHours: 10,
    unassignedTaskCount: 0,
    skillGapTaskCount: 1,
    ...overrides,
  };
}

/** The echo of "no filter": every task matches. */
export function planFilter(overrides: Partial<PlanFilter> = {}): PlanFilter {
  return { q: null, assignee: null, layer: null, status: null, matchedTaskCount: 3, ...overrides };
}

export function hoursSplitRow(overrides: Partial<HoursSplitRow> = {}): HoursSplitRow {
  return {
    key: 'E1',
    label: 'Foundations',
    assignedHours: 36,
    unassignedHours: 0,
    skillGapHours: 0,
    totalHours: 36,
    ...overrides,
  };
}

/** The tree, totals, filter echo, filter options and charts of `planVersion()`, unfiltered. */
export function planHierarchy(): Pick<
  PlanVersion,
  'totals' | 'epics' | 'filter' | 'filterOptions' | 'charts'
> {
  return {
    totals: planTotals(),
    epics: [
      planEpicNode({
        rollup: planRollup({ taskCount: 2, estimatedHours: 36, assignedHours: 36 }),
        people: [
          nodePerson({ assignedHours: 28 }),
          nodePerson({
            memberId: MEMBER_BEN,
            memberName: 'Ben Cole',
            assignedHours: 8,
            ownedStoryCount: 0,
          }),
        ],
        stories: [
          planStoryNode(),
          planStoryNode({
            storyId: 'S1.2',
            title: 'Services',
            rollup: planRollup({ estimatedHours: 20, assignedHours: 20 }),
            owner: { memberId: MEMBER_ANNA, memberName: 'Anna Berg', storyHours: 12 },
            people: [
              nodePerson({ assignedHours: 12 }),
              nodePerson({
                memberId: MEMBER_BEN,
                memberName: 'Ben Cole',
                assignedHours: 8,
                ownedStoryCount: 0,
              }),
            ],
            taskIds: ['T2'],
          }),
        ],
      }),
      planEpicNode({
        epicId: 'E2',
        title: 'Dashboard',
        rollup: planRollup({
          estimatedHours: 10,
          assignedHours: 0,
          skillGapHours: 10,
          skillGapTaskCount: 1,
        }),
        people: [],
        stories: [
          planStoryNode({
            storyId: 'S2.1',
            title: 'Dashboard views',
            owner: null,
            rollup: planRollup({
              estimatedHours: 10,
              assignedHours: 0,
              skillGapHours: 10,
              skillGapTaskCount: 1,
            }),
            people: [],
            taskIds: ['T3'],
          }),
        ],
      }),
    ],
    filter: planFilter(),
    filterOptions: {
      people: [
        { memberId: MEMBER_ANNA, memberName: 'Anna Berg' },
        { memberId: MEMBER_BEN, memberName: 'Ben Cole' },
      ],
      layers: ['Database', 'Backend', 'Frontend'],
    },
    charts: {
      hoursByEpic: [
        hoursSplitRow(),
        hoursSplitRow({
          key: 'E2',
          label: 'Dashboard',
          assignedHours: 0,
          skillGapHours: 10,
          totalHours: 10,
        }),
      ],
      peopleLoad: [
        {
          memberId: MEMBER_ANNA,
          memberName: 'Anna Berg',
          assignedHours: 28,
          availableHours: 72,
          utilisationPercent: 39,
        },
        {
          memberId: MEMBER_BEN,
          memberName: 'Ben Cole',
          assignedHours: 8,
          availableHours: 0,
          utilisationPercent: null,
        },
      ],
      hoursByLayer: [
        hoursSplitRow({ key: 'Backend', label: 'Backend', assignedHours: 20, totalHours: 20 }),
        hoursSplitRow({ key: 'Database', label: 'Database', assignedHours: 16, totalHours: 16 }),
        hoursSplitRow({
          key: 'Frontend',
          label: 'Frontend',
          assignedHours: 0,
          skillGapHours: 10,
          totalHours: 10,
        }),
      ],
      hoursBySkill: [
        hoursSplitRow({ key: 'csharp', label: 'C#', assignedHours: 20, totalHours: 20 }),
        hoursSplitRow({ key: 'sql', label: 'SQL', assignedHours: 16, totalHours: 16 }),
        hoursSplitRow({
          key: 'angular',
          label: 'Angular',
          assignedHours: 0,
          skillGapHours: 10,
          totalHours: 10,
        }),
      ],
    },
  };
}
