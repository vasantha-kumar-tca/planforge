import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { Button, type ButtonVariant } from '../button/button';
import { Dialog } from '../dialog/dialog';
import { nextUniqueId } from '../unique-id';

/**
 * Asks the user to confirm an action. It is destructive by default (`danger` button); a harmless one, such as
 * restoring an earlier plan version, uses `confirmVariant="primary"`. Focus starts on Cancel, the safe choice.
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
  /** `danger` for a destructive action, `primary` when nothing is lost. */
  readonly confirmVariant = input<Extract<ButtonVariant, 'danger' | 'primary'>>('danger');
  /** The safe choice's text; "Cancel" unless the question reads better with another word ("Stay"). */
  readonly cancelLabel = input('Cancel');
  readonly busy = input(false);
  readonly error = input<string | null>(null);
  /** When set, the error offers this action beside it, for example "Reload" after a conflict. */
  readonly errorActionLabel = input<string | null>(null);
  readonly confirmed = output();
  readonly cancelled = output();
  readonly errorActionRequested = output();

  protected readonly messageId = nextUniqueId('rm-confirm-message');

  protected cancel(): void {
    if (!this.busy()) {
      this.cancelled.emit();
    }
  }
}
