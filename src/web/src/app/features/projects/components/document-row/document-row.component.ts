import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { Button } from '../../../../shared/ui/button/button';
import { Icon } from '../../../../shared/ui/icon/icon';
import { IconButton } from '../../../../shared/ui/icon-button/icon-button';
import { ProcessingStatus } from '../../../../shared/ui/processing-status/processing-status';
import { type DocumentRow } from '../../data-access/document-row';
import {
  LIVE_PROGRESS_LOST_MESSAGE,
  REFRESHING_STATUS_MESSAGE,
  REFRESH_FAILED_MESSAGE,
} from '../../data-access/projects-messages';
import { formatSize } from '../../format-size';
import {
  ACTION_LABELS,
  actionsOf,
  fileNameSegments,
  statusViewOf,
  type RowAction,
} from './document-row-view';

/** The label a Button shows while busy; keep in step with `busyLabel` in the template. */
const REFRESHING_BUTTON_LABEL = 'Refreshing…';

interface ActionButton {
  readonly action: RowAction;
  readonly text: string;
  readonly accessibleName: string;
}

/** The line under the stage when the live stream is lost, being refreshed, or the refresh failed. */
function liveNoteOf(row: DocumentRow): string | null {
  switch (row.liveProgress) {
    case 'lost':
      return LIVE_PROGRESS_LOST_MESSAGE;
    case 'refreshing':
      return REFRESHING_STATUS_MESSAGE;
    case 'refreshFailed':
      return REFRESH_FAILED_MESSAGE;
    default:
      return null;
  }
}

/**
 * One document as a row of the documents table: its name, size and stage, and the buttons that
 * apply to that stage. It shows the row and reports which button was pressed; every decision is
 * the page's or a store's. Delete is a trash icon button shown on hover or focus; the other
 * actions are text buttons because they need to be read.
 */
@Component({
  selector: 'tr[rmDocumentRow]',
  imports: [Button, Icon, IconButton, ProcessingStatus],
  templateUrl: './document-row.component.html',
  styleUrl: './document-row.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { role: 'row' },
})
export class DocumentRowComponent {
  readonly row = input.required<DocumentRow>();
  readonly previewRequested = output<string>();
  readonly deleteRequested = output<string>();
  readonly cancelUploadRequested = output<string>();
  readonly retryUploadRequested = output<string>();
  readonly removeRequested = output<string>();
  readonly refreshStatusRequested = output<string>();

  protected readonly nameSegments = computed(() => fileNameSegments(this.row().fileName));
  protected readonly status = computed(() => statusViewOf(this.row()));
  protected readonly liveNote = computed(() => liveNoteOf(this.row()));
  protected readonly size = computed(() => formatSize(this.row().sizeBytes));
  protected readonly isRefreshing = computed(() => this.row().liveProgress === 'refreshing');
  protected readonly buttons = computed<readonly ActionButton[]>(() => {
    const { fileName } = this.row();
    return actionsOf(this.row()).map((action) => {
      // The visible text changes while refreshing, so the name must change with it (WCAG 2.5.3).
      const visibleText =
        action === 'refresh' && this.isRefreshing()
          ? REFRESHING_BUTTON_LABEL
          : ACTION_LABELS[action];
      return { action, text: ACTION_LABELS[action], accessibleName: `${visibleText} ${fileName}` };
    });
  });

  protected request(action: RowAction): void {
    const { key } = this.row();
    switch (action) {
      case 'preview':
        this.previewRequested.emit(key);
        break;
      case 'cancel':
        this.cancelUploadRequested.emit(key);
        break;
      case 'retry':
        this.retryUploadRequested.emit(key);
        break;
      case 'remove':
        this.removeRequested.emit(key);
        break;
      case 'refresh':
        this.refreshStatusRequested.emit(key);
        break;
      case 'delete':
        this.deleteRequested.emit(key);
        break;
    }
  }
}
