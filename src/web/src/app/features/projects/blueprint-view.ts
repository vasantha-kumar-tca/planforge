import { blueprintPhaseOf } from './blueprint-phase';
import { type PlanningRun } from './models/planning.model';

/** What the Blueprint tab shows: a skeleton, the failure, the live run, or the blueprint. */
export type BlueprintView = 'loading' | 'failed' | 'run' | 'blueprint';

/** What the tab knows when it picks a view. */
export interface BlueprintViewInput {
  /** Null until the run has loaded. */
  readonly run: PlanningRun | null;
  readonly runLoadFailed: boolean;
  readonly blueprintLoadFailed: boolean;
  readonly hasBlueprint: boolean;
}

/** Picks the view of the Blueprint tab from the run and the state of the blueprint load. */
export function blueprintViewOf(input: BlueprintViewInput): BlueprintView {
  const { run } = input;
  if (run === null) {
    return input.runLoadFailed ? 'failed' : 'loading';
  }
  if (blueprintPhaseOf(run) === null) {
    // The step guard keeps a run without a blueprint away; the frame hands over to Requirements.
    return 'loading';
  }
  if (run.status === 'Running' && run.stage !== 'ApplyingDecision') {
    return 'run';
  }
  if (input.blueprintLoadFailed) {
    return 'failed';
  }
  return input.hasBlueprint ? 'blueprint' : 'loading';
}
