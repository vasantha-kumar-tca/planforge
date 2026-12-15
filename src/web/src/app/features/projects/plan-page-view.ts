import { type PlanVersion } from './models/plan.model';
import { type LoadStatus } from './data-access/projects-outcomes';
import { type SegmentedOption } from '../../shared/ui/segmented-control/segmented-control';

/** What the Plan tab shows in its body. The step guard only opens the tab when a plan exists. */
export type PlanView = 'loading' | 'failed' | 'missing' | 'plan';

/** What the plan store knows: the read status of the latest plan version and the version itself. */
export interface PlanPageState {
  readonly planLoadStatus: LoadStatus;
  readonly plan: PlanVersion | null;
}

/** Decides which body the Plan tab shows. */
export function planViewOf(state: PlanPageState): PlanView {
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
