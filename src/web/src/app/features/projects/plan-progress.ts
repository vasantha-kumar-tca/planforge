import { type PlanningRun, type PlanningStage } from './models/planning.model';

const STAGES_AFTER_APPROVAL: readonly PlanningStage[] = [
  'ApplyingDecision',
  'DecomposingTasks',
  'AllocatingCapacity',
  'ReviewingRisks',
];

/**
 * True while the plan is being made, or the run failed while making it: after the user approved
 * the blueprint and before the run is Plan ready. The Plan tab then shows the run instead of
 * saying there is no plan. An old run that was approved before task planning existed
 * (`BlueprintApproved`) is not included: it never produces tasks, so there is nothing to wait for.
 */
export function isPlanInProgress(run: PlanningRun): boolean {
  return (
    (run.status === 'Running' || run.status === 'Failed') &&
    STAGES_AFTER_APPROVAL.includes(run.stage)
  );
}
