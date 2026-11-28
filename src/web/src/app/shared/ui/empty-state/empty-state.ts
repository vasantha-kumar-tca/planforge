import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import type { HeadingLevel } from '../heading-level';

/** A page-level panel for "nothing here yet". Project the primary action that fixes it. */
@Component({
  selector: 'rm-empty-state',
  templateUrl: './empty-state.html',
  styleUrl: './empty-state.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class EmptyState {
  readonly heading = input.required<string>();
  /** The level of the heading element; pick the one that fits the page outline. */
  readonly headingLevel = input<HeadingLevel>(2);
  readonly message = input.required<string>();
}
