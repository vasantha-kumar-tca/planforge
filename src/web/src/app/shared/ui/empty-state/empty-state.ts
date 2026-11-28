import { ChangeDetectionStrategy, Component, input } from '@angular/core';

/** A page-level panel for "nothing here yet". Project the primary action that fixes it. */
@Component({
  selector: 'rm-empty-state',
  templateUrl: './empty-state.html',
  styleUrl: './empty-state.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class EmptyState {
  readonly heading = input.required<string>();
  readonly message = input.required<string>();
}
