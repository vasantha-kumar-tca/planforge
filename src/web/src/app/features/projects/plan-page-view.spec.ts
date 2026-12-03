import { planningRun } from './testing/planning.testing';
import { planVersion } from './testing/planning.testing';
import { type PlanPageState, layoutOf, planViewOf } from './plan-page-view';

const READY = planningRun({ status: 'PlanReady', stage: 'AllocatingCapacity' });

function state(overrides: Partial<PlanPageState>): PlanPageState {
  return {
    runLoadStatus: 'loaded',
    run: READY,
    planLoadStatus: 'loaded',
    plan: planVersion(),
    ...overrides,
  };
}

describe('planViewOf', () => {
  it('is loading until the run is read', () => {
    expect(planViewOf(state({ runLoadStatus: 'loading', run: null }))).toBe('loading');
  });

  it('is none when the project has no run, or the run is not planned yet', () => {
    expect(planViewOf(state({ run: null }))).toBe('none');
    expect(planViewOf(state({ run: planningRun({ status: 'AwaitingBlueprintReview' }) }))).toBe(
      'none',
    );
  });

  it('shows the run while the plan is being made', () => {
    const running = planningRun({ status: 'Running', stage: 'DecomposingTasks' });

    expect(planViewOf(state({ run: running, plan: null }))).toBe('run');
  });

  it('is failed when the run or the plan could not be read', () => {
    expect(planViewOf(state({ runLoadStatus: 'failed' }))).toBe('failed');
    expect(planViewOf(state({ planLoadStatus: 'failed', plan: null }))).toBe('failed');
  });

  it('is missing when a Plan ready run has no plan version', () => {
    expect(planViewOf(state({ planLoadStatus: 'notFound', plan: null }))).toBe('missing');
  });

  it('is loading until the plan arrives, then plan', () => {
    expect(planViewOf(state({ planLoadStatus: 'loading', plan: null }))).toBe('loading');
    expect(planViewOf(state({}))).toBe('plan');
  });
});

describe('layoutOf', () => {
  it('is Charts only for view=charts', () => {
    expect(layoutOf('charts')).toBe('charts');
    expect(layoutOf('breakdown')).toBe('breakdown');
    expect(layoutOf('other')).toBe('breakdown');
    expect(layoutOf(null)).toBe('breakdown');
  });
});
