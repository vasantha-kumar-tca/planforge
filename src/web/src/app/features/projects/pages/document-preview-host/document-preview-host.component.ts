import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { DocumentPreviewDialogComponent } from '../../components/document-preview-dialog/document-preview-dialog.component';
import { DocumentPreviewStore } from '../../data-access/document-preview.store';

/** Connects the preview dialog to its store; the project frame draws it once for every step. */
@Component({
  selector: 'rm-document-preview-host',
  imports: [DocumentPreviewDialogComponent],
  templateUrl: './document-preview-host.component.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DocumentPreviewHostComponent {
  protected readonly preview = inject(DocumentPreviewStore);
}
