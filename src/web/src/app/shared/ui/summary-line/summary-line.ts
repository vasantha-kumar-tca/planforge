import { ChangeDetectionStrategy, Component } from '@angular/core';

/**
 * One line of summary text under a view heading, for example "3 gaps · 2 swaps · 4 reviewed".
 * It never wraps: a line that is too long ends in an ellipsis. Anything essential is also in the
 * content below, so the clipped text is never the only place to read it.
 */
@Component({
  selector: 'rm-summary-line',
  template: '<ng-content />',
  styleUrl: './summary-line.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SummaryLine {}
