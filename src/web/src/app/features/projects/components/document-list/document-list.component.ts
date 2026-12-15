import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  Injector,
  afterNextRender,
  effect,
  inject,
  input,
  output,
  untracked,
} from '@angular/core';
import { type DocumentRow } from '../../data-access/document-row';
import { DocumentRowComponent } from '../document-row/document-row.component';
import { type RowAction } from '../document-row/document-row-view';

/**
 * The documents table: one row per document, with the name as row header. It reports which row
 * button was pressed, by the row's `key`. Pages move focus with `focusAction` and
 * `focusFirstAction`; the list itself only hands focus from a Cancel upload button to the Delete
 * (or Remove) button that replaces it when the upload is stored or fails.
 */
@Component({
  selector: 'rm-document-list',
  imports: [DocumentRowComponent],
  templateUrl: './document-list.component.html',
  styleUrl: './document-list.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DocumentListComponent {
  readonly rows = input.required<readonly DocumentRow[]>();
  readonly previewRequested = output<string>();
  readonly deleteRequested = output<string>();
  readonly cancelUploadRequested = output<string>();
  readonly retryUploadRequested = output<string>();
  readonly removeRequested = output<string>();
  readonly refreshStatusRequested = output<string>();

  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);

  constructor() {
    effect(() => {
      const rows = this.rows();
      untracked(() => {
        this.handOffFromCancel(rows);
      });
    });
  }

  /** Focuses one button of a row, found by the row's `key`. */
  focusAction(key: string, action: RowAction): void {
    this.buttonsOf(key)
      .find((button) => button.dataset['action'] === action)
      ?.focus();
  }

  /** Scrolls a row into view in the view's scroll root; focus does not move. */
  reveal(key: string): void {
    this.buttonsOf(key).at(0)?.scrollIntoView({ block: 'nearest' });
  }

  /** Focuses the first button of a row, or nothing when the row is not in the list. */
  focusFirstAction(key: string): void {
    this.buttonsOf(key)[0]?.focus();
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
