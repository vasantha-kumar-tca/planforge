import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  effect,
  inject,
  input,
  output,
  untracked,
  viewChild,
} from '@angular/core';
import { FitPanel } from '../../../../shared/ui/fit-panel/fit-panel';
import { MEDIUM_AND_UP_QUERY, matchesMedia } from '../../../../shared/ui/media-query';
import { type DocumentRow } from '../../data-access/document-row';
import { DocumentRowComponent } from '../document-row/document-row.component';
import { type RowAction } from '../document-row/document-row-view';

/**
 * The Documents list: a fit panel with the count as its heading, then a data table (from 600 px)
 * or cards, or a line saying there are none. It reports which row button was pressed, by the row's `key`. Pages move focus with
 * `focusAction` and `focusFirstAction`; the list itself only hands focus from a Cancel upload
 * button to the Delete button that replaces it when the upload is stored, and from the table or
 * the cards to its heading when the screen width swaps one for the other.
 */
@Component({
  selector: 'rm-document-list',
  imports: [DocumentRowComponent, FitPanel],
  templateUrl: './document-list.component.html',
  styleUrl: './document-list.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DocumentListComponent {
  readonly rows = input.required<readonly DocumentRow[]>();
  readonly headingId = input.required<string>();
  readonly deleteRequested = output<string>();
  readonly cancelUploadRequested = output<string>();
  readonly retryUploadRequested = output<string>();
  readonly removeRequested = output<string>();
  readonly refreshStatusRequested = output<string>();

  protected readonly isTable = matchesMedia(MEDIUM_AND_UP_QUERY);
  protected readonly heading = computed(() => `Documents (${String(this.rows().length)})`);

  private readonly titleElement = viewChild.required<ElementRef<HTMLElement>>('titleElement');
  private readonly panel = viewChild.required(FitPanel);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);

  constructor() {
    effect(() => {
      const rows = this.rows();
      untracked(() => {
        this.handOffFromCancel(rows);
      });
    });
    effect(() => {
      this.isTable();
      untracked(() => {
        this.handOffToHeading();
      });
    });
  }

  /** Focuses the list heading. */
  focusHeading(): void {
    this.titleElement().nativeElement.focus();
  }

  /** Focuses one button of a row, found by the row's `key`. */
  focusAction(key: string, action: RowAction): void {
    this.buttonsOf(key)
      .find((button) => button.dataset['action'] === action)
      ?.focus();
  }

  /** Scrolls a row into view in the panel body; focus does not move. */
  reveal(key: string): void {
    const button = this.buttonsOf(key).at(0);
    if (button !== undefined) {
      this.panel().reveal(button);
    }
  }

  /** Focuses the first button of a row, or nothing when the row is not in the list. */
  focusFirstAction(key: string): void {
    this.buttonsOf(key)[0]?.focus();
  }

  /**
   * Swapping the table for cards (or back) removes the focused element and focus would drop to
   * `<body>`. The effect runs before the view updates, so focus is still inside the old
   * structure; after the new one renders, focus goes to the heading.
   */
  private handOffToHeading(): void {
    const host = this.host.nativeElement;
    if (!host.contains(host.ownerDocument.activeElement)) {
      return;
    }
    afterNextRender(
      () => {
        this.titleElement().nativeElement.focus();
      },
      { injector: this.injector },
    );
  }

  /**
   * The effect runs before the view updates, so the old Cancel upload button is still in the
   * page. If it has focus and its row is now a stored document, focus goes to that row's Delete.
   */
  private handOffFromCancel(rows: readonly DocumentRow[]): void {
    const active = this.host.nativeElement.ownerDocument.activeElement;
    if (!(active instanceof HTMLElement) || active.dataset['action'] !== 'cancel') {
      return;
    }
    const key = active.dataset['rowKey'];
    const row = rows.find((candidate) => candidate.key === key);
    if (key === undefined || row === undefined || row.stage === 'uploading') {
      return;
    }
    afterNextRender(
      () => {
        this.focusAction(key, row.documentId === null ? 'remove' : 'delete');
      },
      { injector: this.injector },
    );
  }

  private buttonsOf(key: string): HTMLButtonElement[] {
    return Array.from(
      this.host.nativeElement.querySelectorAll<HTMLButtonElement>('button[data-row-key]'),
    ).filter((button) => button.dataset['rowKey'] === key);
  }
}
