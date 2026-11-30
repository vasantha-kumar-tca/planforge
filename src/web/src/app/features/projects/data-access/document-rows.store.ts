import { Injectable, computed, signal } from '@angular/core';
import { type DocumentRow } from './document-row';

/**
 * The rows of the Documents list: stored documents first, then local uploads in the order they
 * were added. It only holds and edits rows; the live progress and intake stores decide what
 * changes. Provided by the feature route.
 */
@Injectable()
export class DocumentRowsStore {
  private readonly state = signal<readonly DocumentRow[]>([]);

  readonly rows = this.state.asReadonly();
  readonly uploadingRows = computed(() => this.state().filter((row) => row.stage === 'uploading'));

  find(key: string): DocumentRow | undefined {
    return this.state().find((row) => row.key === key);
  }

  replaceAll(rows: readonly DocumentRow[]): void {
    this.state.set(rows);
  }

  append(row: DocumentRow): void {
    this.state.update((rows) => [...rows, row]);
  }

  update(key: string, change: (row: DocumentRow) => DocumentRow): void {
    this.state.update((rows) => rows.map((row) => (row.key === key ? change(row) : row)));
  }

  remove(key: string): void {
    this.state.update((rows) => rows.filter((row) => row.key !== key));
  }
}
