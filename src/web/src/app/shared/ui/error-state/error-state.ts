import {
  ChangeDetectionStrategy,
  Component,
  type ElementRef,
  input,
  output,
  viewChild,
} from '@angular/core';
import { Button } from '../button/button';
import type { HeadingLevel } from '../heading-level';

/**
 * A page-level panel for a failed load. It is a `role="alert"` so its appearance is announced.
 * Say what failed in the domain's words, then what to check; no codes or raw server text.
 * A page can move focus to the heading with `focusHeading`, so Try again is next in Tab order.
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
  /** The level of the heading element; pick the one that fits the page outline. */
  readonly headingLevel = input<HeadingLevel>(2);
  readonly message = input.required<string>();
  readonly retryLabel = input('Try again');
  readonly retry = output();

  private readonly headingRef = viewChild<ElementRef<HTMLElement>>('headingElement');

  focusHeading(): void {
    this.headingRef()?.nativeElement.focus();
  }
}
