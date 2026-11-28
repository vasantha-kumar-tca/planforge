import { ChangeDetectionStrategy, Component, input } from '@angular/core';

/**
 * A page-level loading panel: a decorative spinner and a text label. It has no live-region role
 * of its own; the page places it inside its persistent `role="status"` region so the label is
 * announced.
 */
@Component({
  selector: 'rm-loading-state',
  templateUrl: './loading-state.html',
  styleUrl: './loading-state.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LoadingState {
  /** What is loading, for example "Loading the resource pool…". */
  readonly label = input.required<string>();
}
