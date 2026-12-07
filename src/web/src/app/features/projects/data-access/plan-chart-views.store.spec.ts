import { TestBed } from '@angular/core/testing';
import { PlanChartViewsStore } from './plan-chart-views.store';

describe('PlanChartViewsStore', () => {
  it('remembers which charts show their table', () => {
    TestBed.configureTestingModule({ providers: [PlanChartViewsStore] });
    const store = TestBed.inject(PlanChartViewsStore);

    store.show('people', true);
    store.show('epic', true);
    store.show('people', false);

    expect([...store.tableViews()]).toEqual(['epic']);
  });
});
