import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { formatCount } from '../../../../shared/format/format-count';
import { Icon } from '../../../../shared/ui/icon/icon';
import { type TechChoice } from '../../models/planning.model';

interface SummaryItem {
  readonly key: string;
  readonly text: string;
  readonly isGap: boolean;
}

/**
 * The summary line of the Blueprint tab: how many technologies, how many potential gaps (a flag
 * the API sets), how many are still to review and how many swaps are pending. It counts list
 * lengths and calculates nothing else. Below 600px the items form a 2 by 2 grid.
 */
@Component({
  selector: 'rm-blueprint-summary',
  imports: [DatePipe, Icon],
  templateUrl: './blueprint-summary.component.html',
  styleUrl: './blueprint-summary.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BlueprintSummaryComponent {
  readonly choices = input.required<readonly TechChoice[]>();
  readonly reviewedCount = input(0);
  readonly swapCount = input(0);
  /** Set for an approved blueprint: the summary then says when, and has nothing left to review. */
  readonly approvedAt = input<string | null>(null);

  protected readonly items = computed<readonly SummaryItem[]>(() => {
    const total = this.choices().length;
    const gaps = this.choices().filter((choice) => choice.potentialGap).length;
    const items: SummaryItem[] = [
      { key: 'total', text: formatCount(total, 'technology', 'technologies'), isGap: false },
    ];
    if (gaps > 0) {
      items.push({
        key: 'gaps',
        text: formatCount(gaps, 'potential gap', 'potential gaps'),
        isGap: true,
      });
    }
    if (this.approvedAt() === null) {
      const toReview = total - this.reviewedCount();
      items.push({
        key: 'review',
        text: toReview === 0 ? 'All reviewed' : `${String(toReview)} to review`,
        isGap: false,
      });
      if (this.swapCount() > 0) {
        items.push({
          key: 'swaps',
          text: `${formatCount(this.swapCount(), 'swap', 'swaps')} pending`,
          isGap: false,
        });
      }
    }
    return items;
  });
}
