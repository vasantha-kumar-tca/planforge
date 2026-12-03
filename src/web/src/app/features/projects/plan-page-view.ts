import { type PlanVersion } from './models/plan.model';
import { type PlanningRun } from './models/planning.model';
import { type LoadStatus } from './data-access/projects-outcomes';
import { type SegmentedOption } from '../../shared/ui/segmented-control/segmented-control';
import { isPlanInProgress } from './plan-progress';

/** What the Plan tab shows in its body. */
export type PlanView = 'loading' | 'none' | 'run' | 'failed' | 'missing' | 'plan';

/** What the stores know: the latest run and the latest plan version, each with its read status. */
export interface PlanPageState {
  readonly runLoadStatus: LoadStatus;
  readonly run: PlanningRun | null;
  readonly planLoadStatus: LoadStatus;
  readonly plan: PlanVersion | null;
}

/** Decides which body the Plan tab shows. The plan is read only for a Plan ready run. */
export function planViewOf(state: PlanPageState): PlanView {
  if (state.runLoadStatus === 'failed') {
    return 'failed';
  }
  const run = state.run;
  if (run === null) {
    return state.runLoadStatus === 'loaded' ? 'none' : 'loading';
  }
  if (isPlanInProgress(run)) {
    return 'run';
  }
  if (run.status !== 'PlanReady') {
    return 'none';
  }
  if (state.planLoadStatus === 'failed') {
    return 'failed';
  }
  if (state.planLoadStatus === 'notFound') {
    return 'missing';
  }
  return state.plan === null ? 'loading' : 'plan';
}

/** Breakdown (the tree and the people) or Charts: the two views of the plan, switched in the address. */
export type PlanLayout = 'breakdown' | 'charts';

export const PLAN_LAYOUT_OPTIONS: readonly SegmentedOption[] = [
  { value: 'breakdown', label: 'Breakdown' },
  { value: 'charts', label: 'Charts' },
];

/** The layout for the `view` value in the address; anything but "charts" is the Breakdown. */
export function layoutOf(view: string | null): PlanLayout {
  return view === 'charts' ? 'charts' : 'breakdown';
}
