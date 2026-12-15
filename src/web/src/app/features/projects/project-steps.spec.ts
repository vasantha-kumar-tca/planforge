import { type PlanningRun } from './models/planning.model';
import { currentStepOf, projectStepsOf } from './project-steps';
import { type ProjectTab } from './project-tab';
import { planningRun } from './testing/planning.testing';

type Case = readonly [
  name: string,
  run: PlanningRun | null,
  hasPlan: boolean,
  states: readonly [
    'done' | 'open' | 'locked',
    'done' | 'open' | 'locked',
    'done' | 'open' | 'locked',
  ],
  current: ProjectTab,
];

const CASES: readonly Case[] = [
  ['no run', null, false, ['open', 'locked', 'locked'], 'documents'],
  [
    'needs clarification',
    planningRun({ status: 'NeedsClarification' }),
    false,
    ['open', 'locked', 'locked'],
    'documents',
  ],
  [
    'analysing',
    planningRun({ status: 'Running', stage: 'Analysing' }),
    false,
    ['open', 'locked', 'locked'],
    'documents',
  ],
  [
    'failed before the blueprint',
    planningRun({ status: 'Failed', stage: 'DesigningBlueprint' }),
    false,
    ['open', 'locked', 'locked'],
    'documents',
  ],
  [
    'awaiting review',
    planningRun({ status: 'AwaitingBlueprintReview', stage: 'DesigningBlueprint' }),
    false,
    ['done', 'open', 'locked'],
    'blueprint',
  ],
  [
    'applying the decision',
    planningRun({ status: 'Running', stage: 'ApplyingDecision' }),
    false,
    ['done', 'open', 'locked'],
    'blueprint',
  ],
  [
    'making tasks',
    planningRun({ status: 'Running', stage: 'DecomposingTasks' }),
    false,
    ['done', 'done', 'locked'],
    'blueprint',
  ],
  [
    'failed while making tasks',
    planningRun({ status: 'Failed', stage: 'AllocatingCapacity' }),
    false,
    ['done', 'open', 'locked'],
    'blueprint',
  ],
  [
    'plan ready',
    planningRun({ status: 'PlanReady', stage: 'ReviewingRisks' }),
    true,
    ['done', 'done', 'done'],
    'plan',
  ],
  [
    'a plan exists and a new run analyses',
    planningRun({ status: 'Running', stage: 'Analysing' }),
    true,
    ['done', 'locked', 'done'],
    'documents',
  ],
  [
    'an old approved run without a plan',
    planningRun({ status: 'BlueprintApproved', stage: 'DesigningBlueprint' }),
    false,
    ['done', 'done', 'locked'],
    'blueprint',
  ],
];

describe('projectStepsOf and currentStepOf', () => {
  it.each(CASES)('%s', (...row) => {
    const [, run, hasPlan, states, current] = row;
    expect(projectStepsOf(run, hasPlan).map((step) => step.state)).toEqual(states);
    expect(currentStepOf(run, hasPlan)).toBe(current);
  });

  it('lists the steps in order with their routes', () => {
    expect(projectStepsOf(null, false).map((step) => step.tab)).toEqual([
      'documents',
      'blueprint',
      'plan',
    ]);
  });

  it.each([
    ['NeedsClarification', 'Needs detail', true],
    ['Running', 'Planning…', false],
    ['Failed', 'Failed', true],
  ] as const)('notes a pre-blueprint %s run on Requirements', (status, text, warning) => {
    const [requirements] = projectStepsOf(planningRun({ status, stage: 'Analysing' }), false);

    expect(requirements.note).toEqual({ text, warning });
  });

  it('calmly notes a blueprint waiting for approval, without a warning', () => {
    const run = planningRun({ status: 'AwaitingBlueprintReview', stage: 'DesigningBlueprint' });

    expect(projectStepsOf(run, false)[1]?.note).toEqual({
      text: 'Ready to approve',
      warning: false,
    });
  });

  it.each([
    ['Running', { text: 'Planning…', warning: false }],
    ['Failed', { text: 'Failed', warning: true }],
  ] as const)('notes a %s run in the plan stages on Blueprint', (status, note) => {
    const run = planningRun({ status, stage: 'DecomposingTasks' });

    expect(projectStepsOf(run, false)[1]?.note).toEqual(note);
    expect(projectStepsOf(run, false)[0]?.note).toBeNull();
  });
});
