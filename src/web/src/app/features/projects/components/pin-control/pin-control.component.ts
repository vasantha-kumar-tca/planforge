import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  inject,
  input,
  output,
} from '@angular/core';
import { Button } from '../../../../shared/ui/button/button';

/**
 * The pin buttons of one task: "Pin to a person" (or "Change pin" when it is pinned) and, for a
 * pinned task, "Unpin". It knows nothing of the dialog that follows or of where it is shown, so
 * the task details can hold it in a panel today and in a modal later.
 */
@Component({
  selector: 'rm-pin-control',
  imports: [Button],
  templateUrl: './pin-control.component.html',
  styleUrl: './pin-control.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PinControlComponent {
  readonly pinned = input.required<boolean>();
  /** The pin of this task is being removed. */
  readonly unpinning = input(false);
  /** A plan write is in flight: both buttons are unavailable. */
  readonly unavailable = input(false);

  readonly pinRequested = output();
  readonly unpinRequested = output();

  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  /** Back to the Pin button after its dialog closed. */
  focusPinButton(): void {
    this.host.nativeElement.querySelector('button')?.focus();
  }
}
