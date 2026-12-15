import { planVersion } from './testing/planning.testing';
import { type PlanPageState, layoutOf, planViewOf } from './plan-page-view';

function state(overrides: Partial<PlanPageState>): PlanPageState {
  return { planLoadStatus: 'loaded', plan: planVersion(), ...overrides };
}

describe('planViewOf', () => {
  it('is loading until the plan is read', () => {
    expect(planViewOf(state({ planLoadStatus: 'idle', plan: null }))).toBe('loading');
    expect(planViewOf(state({ planLoadStatus: 'loading', plan: null }))).toBe('loading');
  });

  it('is failed when the plan could not be read', () => {
    expect(planViewOf(state({ planLoadStatus: 'failed', plan: null }))).toBe('failed');
  });

  it('is missing when the API has no plan version', () => {
    expect(planViewOf(state({ planLoadStatus: 'notFound', plan: null }))).toBe('missing');
  });

  it('is plan once the plan has arrived', () => {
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
