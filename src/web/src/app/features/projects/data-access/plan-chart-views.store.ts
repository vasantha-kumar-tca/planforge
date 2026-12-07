import { Injectable, signal } from '@angular/core';
import { type PlanChartId } from '../models/plan.model';

/**
 * Which charts the user reads as a table instead of bars. A choice for the session: it lives
 * outside the plan store, so a new plan version or a reset does not undo it.
 */
@Injectable()
export class PlanChartViewsStore {
  private readonly tableCharts = signal<ReadonlySet<PlanChartId>>(new Set());

  readonly tableViews = this.tableCharts.asReadonly();

  show(chart: PlanChartId, asTable: boolean): void {
    this.tableCharts.update((current) =>
      asTable ? new Set(current).add(chart) : new Set([...current].filter((id) => id !== chart)),
    );
  }
}
