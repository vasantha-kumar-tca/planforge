import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { LoadChart } from '../../../../shared/ui/load-chart/load-chart';
import { StackedBarChart } from '../../../../shared/ui/stacked-bar-chart/stacked-bar-chart';
import { type PlanChartId, type PlanCharts } from '../../models/plan.model';

/** A chart's table view was turned on or off. */
export interface TableViewChange {
  readonly chart: PlanChartId;
  readonly on: boolean;
}

/**
 * The Charts view of the Plan tab: hours by epic, people load, hours by layer and hours by skill,
 * for the tasks that match the filters. Every number is the API's; the charts only draw them.
 * Which charts show their table is decided by the owner, so it survives leaving the view.
 */
@Component({
  selector: 'rm-plan-charts',
  imports: [LoadChart, StackedBarChart],
  templateUrl: './plan-charts.component.html',
  styleUrl: './plan-charts.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PlanChartsComponent {
  readonly charts = input.required<PlanCharts>();
  /** The plan is being read again: the bars stay and each figure says it is busy. */
  readonly busy = input(false);
  /** The charts that show their table instead of the bars. */
  readonly tableViews = input<ReadonlySet<PlanChartId>>(new Set());
  readonly tableViewChanged = output<TableViewChange>();

  protected readonly noPeopleMessage =
    'No people in the resource pool. Add people, then use Start new run.';

  protected report(chart: PlanChartId, on: boolean): void {
    this.tableViewChanged.emit({ chart, on });
  }
}
