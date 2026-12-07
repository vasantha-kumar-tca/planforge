import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { Icon } from '../../../../shared/ui/icon/icon';
import { type RiskSummary } from '../../models/risk.model';

interface SummaryItemView {
  readonly key: string;
  readonly count: number;
  readonly label: string;
}

/**
 * How many gaps and risks the version has, one count per kind. The counts are the API's; the
 * warning icon appears next to a kind that has findings, and the word stays beside every count.
 */
@Component({
  selector: 'rm-risk-summary-strip',
  imports: [Icon],
  templateUrl: './risk-summary-strip.component.html',
  styleUrl: './risk-summary-strip.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RiskSummaryStripComponent {
  readonly summary = input.required<RiskSummary>();

  protected readonly items = computed<readonly SummaryItemView[]>(() => {
    const summary = this.summary();
    return [
      { key: 'unassignable', count: summary.unassignableCount, label: 'unassignable' },
      { key: 'overloaded', count: summary.overloadedCount, label: 'overloaded' },
      { key: 'bus-factor', count: summary.busFactorCount, label: 'bus factor' },
      { key: 'bottlenecks', count: summary.bottleneckCount, label: 'bottlenecks' },
    ];
  });
}
