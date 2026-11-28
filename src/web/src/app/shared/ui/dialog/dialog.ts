import {
  ChangeDetectionStrategy,
  Component,
  type ElementRef,
  effect,
  input,
  output,
  viewChild,
} from '@angular/core';
import { nextUniqueId } from '../unique-id';

export type DialogSize = 'md' | 'sm';

/**
 * A modal dialog on the native `<dialog>` element, opened with `showModal()` (focus trap, inert
 * page, backdrop). Project the body as content and the buttons as `[rmDialogFooter]`.
 *
 * Focus: on open it goes to the first projected element marked `data-initial-focus`, otherwise
 * to the browser default (the first focusable element). On close it returns to the element that
 * had focus when the dialog opened, if that element still exists; the owner may move focus
 * elsewhere afterwards.
 *
 * Escape does not close the dialog by itself: it emits `cancelRequested` (ignored while `busy`)
 * and the owner decides by setting `open` to false.
 */
@Component({
  selector: 'rm-dialog',
  templateUrl: './dialog.html',
  styleUrl: './dialog.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Dialog {
  readonly open = input(false);
  readonly heading = input.required<string>();
  readonly size = input<DialogSize>('md');
  readonly busy = input(false);
  /** Id of projected intro text that describes the dialog, for `aria-describedby`. */
  readonly descriptionId = input<string | null>(null);
  readonly cancelRequested = output();

  protected readonly titleId = nextUniqueId('rm-dialog-title');

  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');
  private opener: HTMLElement | null = null;

  constructor() {
    effect(() => {
      if (this.open()) {
        this.show(this.dialog().nativeElement);
      } else {
        this.hide(this.dialog().nativeElement);
      }
    });
  }

  protected onCancel(event: Event): void {
    event.preventDefault();
    if (!this.busy()) {
      this.cancelRequested.emit();
    }
  }

  private show(dialog: HTMLDialogElement): void {
    if (dialog.open) {
      return;
    }
    const active = dialog.ownerDocument.activeElement;
    this.opener = active instanceof HTMLElement ? active : null;
    dialog.showModal();
    dialog.querySelector<HTMLElement>('[data-initial-focus]')?.focus();
  }

  private hide(dialog: HTMLDialogElement): void {
    if (!dialog.open) {
      return;
    }
    dialog.close();
    if (this.opener?.isConnected === true) {
      this.opener.focus();
    }
    this.opener = null;
  }
}
