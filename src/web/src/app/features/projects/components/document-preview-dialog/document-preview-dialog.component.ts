import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { Button } from '../../../../shared/ui/button/button';
import { EmptyState } from '../../../../shared/ui/empty-state/empty-state';
import { ErrorState } from '../../../../shared/ui/error-state/error-state';
import { Dialog } from '../../../../shared/ui/dialog/dialog';
import { Icon } from '../../../../shared/ui/icon/icon';
import { LoadingState } from '../../../../shared/ui/loading-state/loading-state';
import {
  PREVIEW_DOWNLOAD_FAILED_MESSAGE,
  PREVIEW_ERROR_HEADING,
  PREVIEW_ERROR_MESSAGE,
  PREVIEW_LOADING_LABEL,
  PREVIEW_NOT_AVAILABLE_HEADING,
  PREVIEW_NOT_AVAILABLE_MESSAGE,
  PREVIEW_UNSUPPORTED_HEADING,
} from '../../data-access/document-preview-messages';
import { type DownloadState, type PreviewState } from '../../data-access/document-preview.store';
import { PdfPagesComponent } from '../pdf-pages/pdf-pages.component';
import { TextPreviewComponent } from '../text-preview/text-preview.component';
import { WordPreviewComponent } from '../word-preview/word-preview.component';

/**
 * The modal that shows one uploaded document: its pages, content or text, or why there is
 * nothing to show. It draws the state it is given and reports what the user pressed; the
 * `DocumentPreviewStore` decides everything else. Download is offered whenever the original file
 * can still be fetched.
 */
@Component({
  selector: 'rm-document-preview-dialog',
  imports: [
    Button,
    Dialog,
    EmptyState,
    ErrorState,
    Icon,
    LoadingState,
    PdfPagesComponent,
    TextPreviewComponent,
    WordPreviewComponent,
  ],
  templateUrl: './document-preview-dialog.component.html',
  styleUrl: './document-preview-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DocumentPreviewDialogComponent {
  readonly open = input.required<boolean>();
  readonly fileName = input.required<string>();
  readonly state = input.required<PreviewState>();
  readonly canDownload = input.required<boolean>();
  readonly downloadState = input.required<DownloadState>();
  readonly closed = output();
  readonly retried = output();
  readonly downloaded = output();
  readonly pdfFailed = output();

  protected readonly loadingLabel = PREVIEW_LOADING_LABEL;
  protected readonly notAvailableHeading = PREVIEW_NOT_AVAILABLE_HEADING;
  protected readonly notAvailableMessage = PREVIEW_NOT_AVAILABLE_MESSAGE;
  protected readonly unsupportedHeading = PREVIEW_UNSUPPORTED_HEADING;
  protected readonly errorHeading = PREVIEW_ERROR_HEADING;
  protected readonly errorMessage = PREVIEW_ERROR_MESSAGE;
  protected readonly downloadFailedMessage = PREVIEW_DOWNLOAD_FAILED_MESSAGE;
}
