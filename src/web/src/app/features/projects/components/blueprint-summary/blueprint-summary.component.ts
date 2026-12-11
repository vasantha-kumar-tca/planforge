import { formatDate } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  LOCALE_ID,
  computed,
  inject,
  input,
} from '@angular/core';
import { formatCount } from '../../../../shared/format/format-count';
import { type SummaryItem, SummaryItems } from '../../../../shared/ui/summary-items/summary-items';
import { type PlanningScope, type TechChoice } from '../../models/planning.model';
import { planningScopeLine } from '../../planning-scope-line';

/**
 * The summary line of the Blueprint tab: how many technologies, how many potential gaps (a flag
 * the API sets), how many are still to review and how many swaps are pending. It counts list
 * lengths and calculates nothing else. Rendering is shared with the other tabs (`rm-summary-items`).
 */
@Component({
  selector: 'rm-blueprint-summary',
  imports: [SummaryItems],
  template: '<rm-summary-items [items]="items()" />',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BlueprintSummaryComponent {
  readonly choices = input.required<readonly TechChoice[]>();
  readonly reviewedCount = input(0);
  readonly swapCount = input(0);
  /** Set for an approved blueprint: the summary then says when, and has nothing left to review. */
  readonly approvedAt = input<string | null>(null);
  /** Who the run was made for; null shows no scope item. */
  readonly scope = input<PlanningScope | null>(null);

  private readonly locale = inject(LOCALE_ID);

  protected readonly items = computed<readonly SummaryItem[]>(() => {
    const total = this.choices().length;
    const gaps = this.choices().filter((choice) => choice.potentialGap).length;
    const items: SummaryItem[] = [
      { key: 'total', text: formatCount(total, 'technology', 'technologies'), icon: null },
    ];
    if (gaps > 0) {
      items.push({
        key: 'gaps',
        text: formatCount(gaps, 'potential gap', 'potential gaps'),
        icon: 'warning',
      });
    }
    if (this.approvedAt() === null) {
      const toReview = total - this.reviewedCount();
      items.push({
        key: 'review',
        text: toReview === 0 ? 'All reviewed' : `${String(toReview)} to review`,
        icon: null,
      });
      if (this.swapCount() > 0) {
        items.push({
          key: 'swaps',
          text: `${formatCount(this.swapCount(), 'swap', 'swaps')} pending`,
          icon: null,
        });
      }
    }
    const approved = this.approvedAt();
    if (approved !== null) {
      items.push({
        key: 'approved',
        text: `Approved on ${formatDate(approved, 'd MMM y', this.locale)}`,
        icon: null,
      });
    }
    const scope = this.scope();
    if (scope !== null) {
      items.push({ key: 'scope', text: planningScopeLine(scope), icon: null });
    }
    return items;
  });
}
