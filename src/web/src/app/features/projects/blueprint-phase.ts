import { type PlanningRun, type PlanningStage } from './models/planning.model';

/** The stages after the user approved the blueprint, once the work is being broken into tasks. */
const TASK_STAGES: readonly PlanningStage[] = [
  'DecomposingTasks',
  'AllocatingCapacity',
  'ReviewingRisks',
];

/** Which blueprint a run has: the one in review, the approved one, or none yet. */
export type BlueprintPhase = 'review' | 'approved';

/**
 * Tells the Blueprint tab and the project frame which blueprint to read for a run. A run that is
 * applying the user's decision still shows the draft; one that is breaking the work into tasks
 * already has the approved blueprint.
 */
export function blueprintPhaseOf(run: PlanningRun): BlueprintPhase | null {
  switch (run.status) {
    case 'AwaitingBlueprintReview':
      return 'review';
    case 'BlueprintApproved':
    case 'PlanReady':
    case 'Completed':
      return 'approved';
    case 'Running':
      return runningPhaseOf(run);
    default:
      return null;
  }
}

function runningPhaseOf(run: PlanningRun): BlueprintPhase | null {
  if (run.stage === 'ApplyingDecision') {
    return 'review';
  }
  return TASK_STAGES.includes(run.stage) ? 'approved' : null;
}
