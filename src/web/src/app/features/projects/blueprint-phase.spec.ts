import { blueprintPhaseOf } from './blueprint-phase';
import { type PlanningRunStatus, type PlanningStage } from './models/planning.model';
import { planningRun } from './testing/planning.testing';

describe('blueprintPhaseOf', () => {
  const cases: readonly [PlanningRunStatus, PlanningStage, 'review' | 'approved' | null][] = [
    ['AwaitingBlueprintReview', 'DesigningBlueprint', 'review'],
    ['BlueprintApproved', 'ApplyingDecision', 'approved'],
    ['PlanReady', 'AllocatingCapacity', 'approved'],
    ['Completed', 'AllocatingCapacity', 'approved'],
    ['Running', 'Analysing', null],
    ['Running', 'DesigningBlueprint', null],
    ['Running', 'ApplyingDecision', 'review'],
    ['Running', 'DecomposingTasks', 'approved'],
    ['Running', 'AllocatingCapacity', 'approved'],
    ['Running', 'ReviewingRisks', 'approved'],
    ['Failed', 'Analysing', null],
  ];

  it.each(cases)('maps %s at %s to %s', (status, stage, expected) => {
    expect(blueprintPhaseOf(planningRun({ status, stage }))).toBe(expected);
  });
});
