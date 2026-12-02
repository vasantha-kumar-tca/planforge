import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { Icon } from '../icon/icon';

/** The icon in front of a fact: a warning for a gap, a check for something done. */
export type SummaryItemIcon = 'warning' | 'done';

/** One fact of a view summary, for example "3 tasks". A `warning` item also gets the gap colour. */
export interface SummaryItem {
  readonly key: string;
  readonly text: string;
  readonly icon: SummaryItemIcon | null;
}

/**
 * The summary line of a view: a few short facts. From 600px they sit on one line separated by a
 * middle dot; below that they form a grid of two columns. It only shows what it is given, so the
 * owner counts and words the facts.
 */
@Component({
  selector: 'rm-summary-items',
  imports: [Icon],
  templateUrl: './summary-items.html',
  styleUrl: './summary-items.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SummaryItems {
  readonly items = input.required<readonly SummaryItem[]>();
}
