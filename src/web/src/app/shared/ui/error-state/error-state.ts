import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { Button } from '../button/button';

/**
 * A page-level panel for a failed load. It is a `role="alert"` so its appearance is announced.
 * Say what failed in the domain's words, then what to check; no codes or raw server text.
 */
@Component({
  selector: 'rm-error-state',
  imports: [Button],
  templateUrl: './error-state.html',
  styleUrl: './error-state.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ErrorState {
  readonly heading = input.required<string>();
  readonly message = input.required<string>();
  readonly retryLabel = input('Try again');
  readonly retry = output();
}
