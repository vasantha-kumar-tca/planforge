import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import {
  OverflowMenu,
  type OverflowMenuItem,
} from '../../../../shared/ui/overflow-menu/overflow-menu';
import { canPreview } from '../../data-access/document-row';
import { DocumentPreviewStore } from '../../data-access/document-preview.store';
import { DocumentRowsStore } from '../../data-access/document-rows.store';

/**
 * "View documents" on the Blueprint step: a menu of the project's documents that opens the
 * preview dialog of the frame, so the blueprint stays where it is. Hidden while no document is
 * stored. The menu's trigger is the element focus returns to when the dialog closes.
 */
@Component({
  selector: 'rm-view-documents-menu',
  imports: [OverflowMenu],
  templateUrl: './view-documents-menu.component.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ViewDocumentsMenuComponent {
  readonly projectId = input.required<string>();

  private readonly rows = inject(DocumentRowsStore);
  private readonly preview = inject(DocumentPreviewStore);

  protected readonly items = computed<readonly OverflowMenuItem[]>(() =>
    this.rows
      .rows()
      .filter(canPreview)
      .map((row) => ({ id: row.key, label: row.fileName })),
  );

  protected open(key: string): void {
    const row = this.rows.find(key);
    if (row === undefined || row.documentId === null) {
      return;
    }
    void this.preview.open({
      projectId: this.projectId(),
      documentId: row.documentId,
      fileName: row.fileName,
    });
  }
}
