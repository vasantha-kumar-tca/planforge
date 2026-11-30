import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { Button } from '../button/button';
import { Dialog } from '../dialog/dialog';
import { nextUniqueId } from '../unique-id';

/**
 * Asks the user to confirm a destructive action. Focus starts on Cancel, the safe choice.
 * Escape and Cancel emit `cancelled`; while `busy` both are ignored. The owner closes the
 * dialog by setting `open` to false.
 */
@Component({
  selector: 'rm-confirm-dialog',
  imports: [Button, Dialog],
  templateUrl: './confirm-dialog.html',
  styleUrl: './confirm-dialog.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ConfirmDialog {
  readonly open = input(false);
  /** A question that names the thing, for example "Delete Rahul Mehta?". */
  readonly heading = input.required<string>();
  /** One sentence on the consequence. */
  readonly message = input.required<string>();
  /** The action's verb, for example "Delete". Never "OK" or "Yes". */
  readonly confirmLabel = input.required<string>();
  readonly busyLabel = input.required<string>();
  /** The safe choice's text; "Cancel" unless the question reads better with another word ("Stay"). */
  readonly cancelLabel = input('Cancel');
  readonly busy = input(false);
  readonly error = input<string | null>(null);
  readonly confirmed = output();
  readonly cancelled = output();

  protected readonly messageId = nextUniqueId('rm-confirm-message');

  protected cancel(): void {
    if (!this.busy()) {
      this.cancelled.emit();
    }
  }
}
