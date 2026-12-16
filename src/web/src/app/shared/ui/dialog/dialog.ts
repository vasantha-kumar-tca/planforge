import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  type ElementRef,
  effect,
  inject,
  input,
  output,
  viewChild,
} from '@angular/core';
import { Icon } from '../icon/icon';
import { IconButton } from '../icon-button/icon-button';
import { nextUniqueId } from '../unique-id';

/** `sm` confirms, `md` forms, `lg` details (facts, a small table and actions). */
export type DialogSize = 'md' | 'sm' | 'lg';

/**
 * A modal dialog on the native `<dialog>` element, opened with `showModal()` (focus trap, inert
 * page, backdrop). Project the body as content and the buttons as `[rmDialogFooter]`.
 *
 * Focus: on open it goes to the first projected element marked `data-initial-focus`, otherwise
 * to the browser default (the first focusable element). On close it returns to the element that
 * had focus when the dialog opened, if that element still exists; the owner may move focus
 * elsewhere afterwards.
 *
 * Size `lg` can show a header close button (set `closeLabel`; it emits `cancelRequested` like
 * Escape) and a line above the title (project `[rmDialogAbove]`, for example a breadcrumb). A
 * dialog can be opened from a dialog: the child sits on top and handles Escape first.
 *
 * Escape does not close the dialog by itself: it emits `cancelRequested` (ignored while `busy`)
 * and the owner decides by setting `open` to false.
 */
@Component({
  selector: 'rm-dialog',
  imports: [Icon, IconButton],
  templateUrl: './dialog.html',
  styleUrl: './dialog.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Dialog {
  readonly open = input(false);
  readonly heading = input.required<string>();
  readonly size = input<DialogSize>('md');
  readonly busy = input(false);
  /** The accessible name of the header close button; the button is shown only when this is set. */
  readonly closeLabel = input<string | null>(null);
  /** Moves focus to the title on open, for a dialog that is read first (details). */
  readonly focusTitleOnOpen = input(false);
  /** Hands the body height to the content, which then scrolls itself (a viewer); the body does not scroll. */
  readonly fillBody = input(false);
  /** Id of projected intro text that describes the dialog, for `aria-describedby`. */
  readonly descriptionId = input<string | null>(null);
  readonly cancelRequested = output();

  protected readonly titleId = nextUniqueId('rm-dialog-title');

  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');
  private readonly title = viewChild.required<ElementRef<HTMLElement>>('title');
  private opener: HTMLElement | null = null;

  constructor() {
    // An owner that removes an open dialog (an `@if` turning false) still gets focus restored.
    inject(DestroyRef).onDestroy(() => {
      this.hide(this.dialog().nativeElement);
    });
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

  /** Moves focus to the title, for example after the owner swapped the content. */
  focusTitle(): void {
    this.title().nativeElement.focus();
  }

  /** Moves focus to the first element of the dialog that matches `selector`, for example a footer button. */
  focusIn(selector: string): void {
    this.dialog().nativeElement.querySelector<HTMLElement>(selector)?.focus();
  }

  protected onCancelClick(): void {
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
    if (this.focusTitleOnOpen()) {
      this.focusTitle();
    } else {
      dialog.querySelector<HTMLElement>('[data-initial-focus]')?.focus();
    }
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
