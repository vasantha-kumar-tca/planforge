import { type PlanningRunStatus, type PlanningStage } from './models/planning.model';
import { isPlanInProgress } from './plan-progress';
import { planningRun } from './testing/planning.testing';

describe('isPlanInProgress', () => {
  it.each<[PlanningRunStatus, PlanningStage, boolean]>([
    ['Running', 'Analysing', false],
    ['Running', 'DesigningBlueprint', false],
    ['AwaitingBlueprintReview', 'DesigningBlueprint', false],
    ['Running', 'ApplyingDecision', true],
    ['Running', 'DecomposingTasks', true],
    ['Running', 'AllocatingCapacity', true],
    ['Running', 'ReviewingRisks', true],
    ['Failed', 'ReviewingRisks', true],
    ['Failed', 'DecomposingTasks', true],
    ['Failed', 'Analysing', false],
    ['BlueprintApproved', 'ApplyingDecision', false],
    ['PlanReady', 'AllocatingCapacity', false],
  ])('%s at %s is %s', (status, stage, expected) => {
    expect(isPlanInProgress(planningRun({ status, stage }))).toBe(expected);
  });
});
