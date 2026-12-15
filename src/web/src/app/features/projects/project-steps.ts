import { blueprintPhaseOf } from './blueprint-phase';
import { type PlanningRun } from './models/planning.model';
import { isPlanInProgress } from './plan-progress';
import { type ProjectTab } from './project-tab';

/** Done (checked), open (a link) or locked (visible, not a link). */
export type StepState = 'done' | 'open' | 'locked';

/** How one project step shows in the step navigation. */
export interface ProjectStepState {
  readonly tab: ProjectTab;
  readonly state: StepState;
  /** A short status beside an open step, or null. */
  readonly note: ProjectStepNote | null;
}

export interface ProjectStepNote {
  readonly text: string;
  readonly warning: boolean;
}

/**
 * The three steps of a project and what each one offers now, from the latest run (or none) and
 * whether a plan version exists. Pure: the same inputs always give the same steps.
 */
export function projectStepsOf(
  run: PlanningRun | null,
  hasPlan: boolean,
): readonly ProjectStepState[] {
  const phase = run === null ? null : blueprintPhaseOf(run);
  const planStage = run !== null && isPlanInProgress(run);
  const blueprintOpen = phase !== null || planStage;
  const blueprintDone = phase === 'approved';
  return [
    requirementsStep(run, blueprintOpen || hasPlan),
    blueprintStep(run, blueprintOpen, blueprintDone),
    planStep(hasPlan),
  ];
}

/** The step to show now; used to open a project and to redirect from a locked step. */
export function currentStepOf(run: PlanningRun | null, hasPlan: boolean): ProjectTab {
  if (run === null || run.status === 'NeedsClarification') {
    return 'documents';
  }
  const planStage = isPlanInProgress(run);
  if (!planStage && (run.status === 'Running' || run.status === 'Failed')) {
    return 'documents';
  }
  if (run.status === 'AwaitingBlueprintReview' || planStage) {
    return 'blueprint';
  }
  if (hasPlan) {
    return 'plan';
  }
  return blueprintPhaseOf(run) === null ? 'documents' : 'blueprint';
}

function requirementsStep(run: PlanningRun | null, done: boolean): ProjectStepState {
  return {
    tab: 'documents',
    state: done ? 'done' : 'open',
    note: requirementsNote(run),
  };
}

function requirementsNote(run: PlanningRun | null): ProjectStepNote | null {
  if (run === null || isPlanInProgress(run)) {
    return null;
  }
  if (run.status === 'NeedsClarification') {
    return { text: 'Needs detail', warning: true };
  }
  if (run.status === 'Running') {
    return { text: 'Planning…', warning: false };
  }
  return run.status === 'Failed' ? { text: 'Failed', warning: true } : null;
}

function blueprintStep(run: PlanningRun | null, open: boolean, done: boolean): ProjectStepState {
  if (!open) {
    return { tab: 'blueprint', state: 'locked', note: null };
  }
  return {
    tab: 'blueprint',
    state: done ? 'done' : 'open',
    note: blueprintNote(run),
  };
}

function blueprintNote(run: PlanningRun | null): ProjectStepNote | null {
  if (run === null) {
    return null;
  }
  if (run.status === 'AwaitingBlueprintReview') {
    return { text: 'Ready to approve', warning: false };
  }
  if (!isPlanInProgress(run)) {
    return null;
  }
  return run.status === 'Failed'
    ? { text: 'Failed', warning: true }
    : { text: 'Planning…', warning: false };
}

function planStep(hasPlan: boolean): ProjectStepState {
  return hasPlan
    ? { tab: 'plan', state: 'done', note: null }
    : { tab: 'plan', state: 'locked', note: null };
}
