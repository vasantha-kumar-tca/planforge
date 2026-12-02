import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { formatCount } from '../../../../shared/format/format-count';
import { type SummaryItem, SummaryItems } from '../../../../shared/ui/summary-items/summary-items';
import { type PlanTotals } from '../../models/plan.model';

/**
 * The summary line of the Plan tab: how many tasks, how many of them nobody could take (a gap)
 * and the estimated hours, all from the API's totals. While the plan is read again it says so.
 */
@Component({
  selector: 'rm-plan-summary',
  imports: [SummaryItems],
  template: '<rm-summary-items [items]="items()" />',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PlanSummaryComponent {
  readonly taskCount = input.required<number>();
  readonly totals = input.required<PlanTotals>();
  /** The latest plan version is being read again. */
  readonly reloading = input(false);

  protected readonly items = computed<readonly SummaryItem[]>(() => {
    const totals = this.totals();
    const items: SummaryItem[] = [
      { key: 'tasks', text: formatCount(this.taskCount(), 'task', 'tasks'), icon: null },
    ];
    if (totals.unassignedTaskCount > 0) {
      items.push({
        key: 'unassigned',
        text: `${String(totals.unassignedTaskCount)} unassigned`,
        icon: 'warning',
      });
    }
    if (totals.skillGapTaskCount > 0) {
      items.push({
        key: 'skill-gap',
        text: formatCount(totals.skillGapTaskCount, 'skill gap', 'skill gaps'),
        icon: 'warning',
      });
    }
    items.push({
      key: 'hours',
      text: `${String(totals.estimatedHours)} h estimated`,
      icon: null,
    });
    if (this.reloading()) {
      items.push({ key: 'reloading', text: 'Updating the plan…', icon: null });
    }
    return items;
  });
}
