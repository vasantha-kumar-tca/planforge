import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { formatCount } from '../../../../shared/format/format-count';
import { type SummaryItem, SummaryItems } from '../../../../shared/ui/summary-items/summary-items';
import { type PlanTotals } from '../../models/plan.model';
import { type PlanningScope } from '../../models/planning.model';
import { planningScopeLine } from '../../planning-scope-line';

/** How many tasks match the filters out of how many the plan has, both from the API. */
export interface TaskMatch {
  readonly matched: number;
  readonly total: number;
}

/**
 * The summary line of the Plan tab: epics, stories and tasks, how many tasks nobody could take
 * (a gap) and the estimated hours, all from the API's whole-plan totals. With filters on it adds
 * "Showing n of m tasks". While the plan is read again it says so. The epic and story counts are
 * dropped on a narrow screen (`compact`).
 */
@Component({
  selector: 'rm-plan-summary',
  imports: [SummaryItems],
  template: '<rm-summary-items [items]="items()" />',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PlanSummaryComponent {
  readonly totals = input.required<PlanTotals>();
  /** Set while filters are on; null shows no "Showing" item. */
  readonly showing = input<TaskMatch | null>(null);
  readonly compact = input(false);
  /** The latest plan version is being read again. */
  readonly reloading = input(false);
  /** Who the plan was made for; null shows no scope item. */
  readonly scope = input<PlanningScope | null>(null);

  protected readonly items = computed<readonly SummaryItem[]>(() => {
    const totals = this.totals();
    const items: SummaryItem[] = [];
    if (!this.compact()) {
      items.push(
        { key: 'epics', text: formatCount(totals.epicCount, 'epic', 'epics'), icon: null },
        { key: 'stories', text: formatCount(totals.storyCount, 'story', 'stories'), icon: null },
      );
    }
    items.push({ key: 'tasks', text: formatCount(totals.taskCount, 'task', 'tasks'), icon: null });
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
    items.push({ key: 'hours', text: `${String(totals.estimatedHours)} h estimated`, icon: null });
    const showing = this.showing();
    if (showing !== null) {
      items.push({
        key: 'showing',
        text: `Showing ${String(showing.matched)} of ${formatCount(showing.total, 'task', 'tasks')}`,
        icon: null,
      });
    }
    const scope = this.scope();
    if (scope !== null) {
      items.push({ key: 'scope', text: planningScopeLine(scope), icon: null });
    }
    if (this.reloading()) {
      items.push({ key: 'reloading', text: 'Updating the plan…', icon: null });
    }
    return items;
  });
}
