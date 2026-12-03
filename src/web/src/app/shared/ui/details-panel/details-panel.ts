import { NgTemplateOutlet } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  type ElementRef,
  computed,
  effect,
  input,
  output,
  viewChild,
} from '@angular/core';
import { IconButton } from '../icon-button/icon-button';
import { Icon } from '../icon/icon';
import { MEDIUM_AND_UP_QUERY, WIDE_PANEL_QUERY, matchesMedia } from '../media-query';
import { nextUniqueId } from '../unique-id';

/**
 * The details of the selected row (docs/ux/redesign.md, L3). Project the body as content and the
 * actions as `[rmPanelFooter]`. The head and the footer stay put; only the body scrolls, the one
 * second scroll area the layout allows.
 *
 * - From 1200px it is a non-modal column next to the table, rendered while `open`.
 * - From 600 to 1199px it is a modal sheet from the right edge, below 600px one from the bottom.
 *   It is a native `<dialog>` opened with `showModal()`, so focus is trapped and the page is
 *   inert. Focus returns to the element that had it when the sheet opened.
 *
 * The owner decides when to close: Close, Escape and a click on the scrim emit `closed`. In the
 * column Escape counts while focus is inside the panel; the owner moves focus back to its opener.
 */
@Component({
  selector: 'rm-details-panel',
  imports: [NgTemplateOutlet, IconButton, Icon],
  templateUrl: './details-panel.html',
  styleUrl: './details-panel.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '[class.column]': 'isColumn()', '(keydown.escape)': 'closeColumnOnEscape($event)' },
})
export class DetailsPanel {
  readonly open = input(false);
  readonly heading = input.required<string>();
  /** The id of the panel element, so the control that opens it can name it in `aria-controls`. */
  readonly panelId = input<string | null>(null);
  readonly closed = output();

  protected readonly titleId = nextUniqueId('rm-details-title');
  protected readonly isColumn = matchesMedia(WIDE_PANEL_QUERY);
  private readonly fromRight = matchesMedia(MEDIUM_AND_UP_QUERY);
  protected readonly sheetEdge = computed(() => (this.fromRight() ? 'right' : 'bottom'));

  private readonly dialog = viewChild<ElementRef<HTMLDialogElement>>('dialog');
  private opener: HTMLElement | null = null;

  constructor() {
    // A click on the scrim lands on the dialog element itself, not on its content. It is a mouse
    // shortcut only: Close and Escape are the keyboard ways, so no key handler goes with it.
    effect((onCleanup) => {
      const dialog = this.dialog()?.nativeElement;
      if (dialog === undefined) {
        return;
      }
      const closeOnScrim = (event: MouseEvent): void => {
        if (event.target === dialog) {
          this.closed.emit();
        }
      };
      dialog.addEventListener('click', closeOnScrim);
      onCleanup(() => {
        dialog.removeEventListener('click', closeOnScrim);
      });
    });
    effect(() => {
      const dialog = this.dialog()?.nativeElement;
      if (dialog === undefined) {
        return;
      }
      if (this.open()) {
        this.show(dialog);
      } else {
        this.hide(dialog);
      }
    });
  }

  /** The sheet closes through the dialog's own cancel event; only the column needs the key. */
  protected closeColumnOnEscape(event: Event): void {
    if (this.isColumn() && this.open()) {
      event.preventDefault();
      this.closed.emit();
    }
  }

  protected onCancel(event: Event): void {
    event.preventDefault();
    this.closed.emit();
  }

  private show(dialog: HTMLDialogElement): void {
    if (dialog.open) {
      return;
    }
    const active = dialog.ownerDocument.activeElement;
    this.opener = active instanceof HTMLElement ? active : null;
    dialog.showModal();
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
