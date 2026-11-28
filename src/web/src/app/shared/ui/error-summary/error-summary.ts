import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  inject,
  input,
  viewChild,
} from '@angular/core';
import { nextUniqueId } from '../unique-id';

export interface ErrorSummaryItem {
  readonly message: string;
  /** Id of the field the message is about; null for a problem that belongs to no field. */
  readonly targetId: string | null;
}

/**
 * Lists every problem after a failed submit. An item with a `targetId` is a button that moves
 * focus to that field. The owner calls `focus()` after a failed submit so a screen reader reads
 * the summary at once (it is deliberately not a live region).
 */
@Component({
  selector: 'rm-error-summary',
  templateUrl: './error-summary.html',
  styleUrl: './error-summary.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ErrorSummary {
  readonly heading = input.required<string>();
  readonly items = input.required<readonly ErrorSummaryItem[]>();

  protected readonly headingId = nextUniqueId('rm-error-summary');

  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly panel = viewChild<ElementRef<HTMLElement>>('panel');

  /** Moves focus to the summary panel. Does nothing while there are no errors. */
  focus(): void {
    this.panel()?.nativeElement.focus();
  }

  protected focusField(targetId: string): void {
    this.host.nativeElement.ownerDocument.getElementById(targetId)?.focus();
  }
}
