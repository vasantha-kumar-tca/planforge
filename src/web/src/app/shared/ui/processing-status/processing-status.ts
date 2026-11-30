import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { ProgressBar } from '../progress-bar/progress-bar';

/** What a processing item is doing: drives the icon and colour. */
export type ProcessingKind = 'waiting' | 'running' | 'done' | 'failed';

/**
 * One line of status for a long-running item: an icon, a text label, an optional progress bar
 * with its percentage, and an optional detail. It has no live region; the page announces.
 */
@Component({
  selector: 'rm-processing-status',
  imports: [ProgressBar],
  templateUrl: './processing-status.html',
  styleUrl: './processing-status.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProcessingStatus {
  readonly kind = input.required<ProcessingKind>();
  readonly label = input.required<string>();
  /** Whole percent, or null to show no bar. */
  readonly percentage = input<number | null>(null);
  /** The accessible name of the bar; needed when a percentage is given. */
  readonly progressLabel = input('');
  readonly detail = input<string | null>(null);
}
