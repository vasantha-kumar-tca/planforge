import { HttpErrorResponse } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Subject, firstValueFrom, takeUntil } from 'rxjs';
import { FileDownload } from '../../../core/files/file-download';
import { problemFromError } from '../../../core/http/problem-details';
import { type TextPreview, type WordPreview } from '../models/document-preview.model';
import { fileNameFrom } from './deck-response';
import { PREVIEW_UNSUPPORTED_FALLBACK } from './document-preview-messages';
import { ProjectsApiService } from './projects-api.service';

/** The document the dialog is about; the Download fallback name is `fileName`. */
export interface PreviewTarget {
  readonly projectId: string;
  readonly documentId: string;
  readonly fileName: string;
}

/** What the dialog body shows. `unsupported` also covers a file that could not be read. */
export type PreviewState =
  | { readonly kind: 'closed' }
  | { readonly kind: 'loading' }
  | { readonly kind: 'pdf'; readonly file: Blob }
  | { readonly kind: 'word'; readonly preview: WordPreview }
  | { readonly kind: 'text'; readonly preview: TextPreview }
  | { readonly kind: 'notAvailable' }
  | { readonly kind: 'unsupported'; readonly message: string }
  | { readonly kind: 'error' };

export type DownloadState = 'idle' | 'busy' | 'failed';

const NOT_FOUND = 404;
const UNPROCESSABLE = 422;
const CLOSED: PreviewState = { kind: 'closed' };
const LOADING: PreviewState = { kind: 'loading' };

/** The states with a file worth saving: not loading, not closed, not "deleted". */
const DOWNLOADABLE: readonly PreviewState['kind'][] = [
  'pdf',
  'word',
  'text',
  'unsupported',
  'error',
];

function failureStateOf(error: unknown): PreviewState {
  const status = error instanceof HttpErrorResponse ? error.status : null;
  if (status === NOT_FOUND) {
    return { kind: 'notAvailable' };
  }
  if (status === UNPROCESSABLE) {
    return {
      kind: 'unsupported',
      message: problemFromError(error)?.detail ?? PREVIEW_UNSUPPORTED_FALLBACK,
    };
  }
  return { kind: 'error' };
}

/**
 * The preview dialog of the project frame: one document at a time, opened from the Requirements
 * or the Blueprint step. It asks the API what the document is, fetches the file for a PDF, and
 * saves the original on request. Closing cancels what is in flight. Provided by the frame page.
 */
@Injectable()
export class DocumentPreviewStore {
  private readonly api = inject(ProjectsApiService);
  private readonly fileDownload = inject(FileDownload);
  private readonly target = signal<PreviewTarget | null>(null);
  private readonly current = signal<PreviewState>(CLOSED);
  private readonly downloading = signal<DownloadState>('idle');
  /** A PDF already fetched for the preview; Download reuses it until the dialog closes. */
  private fetchedFile: Blob | null = null;
  private readonly cancelled = new Subject<void>();
  /** Counts opens, retries and closes; a late answer from an older one is dropped. */
  private latest = 0;

  readonly state = this.current.asReadonly();
  readonly downloadState = this.downloading.asReadonly();
  readonly isOpen = computed(() => this.current().kind !== 'closed');
  readonly fileName = computed(() => this.target()?.fileName ?? '');
  readonly canDownload = computed(() => DOWNLOADABLE.includes(this.current().kind));

  async open(target: PreviewTarget): Promise<void> {
    this.target.set(target);
    await this.load(target);
  }

  async retry(): Promise<void> {
    const target = this.target();
    if (target !== null) {
      await this.load(target);
    }
  }

  close(): void {
    this.latest += 1;
    this.cancelled.next();
    this.fetchedFile = null;
    this.target.set(null);
    this.current.set(CLOSED);
    this.downloading.set('idle');
  }

  /** pdf.js could not open or draw the file the API sent; the dialog offers a retry. */
  pdfFailed(): void {
    if (this.current().kind === 'pdf') {
      this.current.set({ kind: 'error' });
    }
  }

  async download(): Promise<void> {
    const target = this.target();
    if (target === null || this.downloading() === 'busy') {
      return;
    }
    const request = this.latest;
    this.downloading.set('busy');
    try {
      if (this.fetchedFile !== null) {
        this.fileDownload.save(this.fetchedFile, target.fileName);
      } else {
        const response = await firstValueFrom(
          this.api
            .getDocumentFile(target.projectId, target.documentId)
            .pipe(takeUntil(this.cancelled)),
        );
        const name = fileNameFrom(response.headers.get('Content-Disposition')) ?? target.fileName;
        this.fileDownload.save(response.body ?? new Blob(), name);
      }
      this.settleDownload(request, 'idle');
    } catch {
      this.settleDownload(request, 'failed');
    }
  }

  private settleDownload(request: number, state: DownloadState): void {
    if (request === this.latest) {
      this.downloading.set(state);
    }
  }

  private async load(target: PreviewTarget): Promise<void> {
    this.latest += 1;
    const request = this.latest;
    this.cancelled.next();
    this.fetchedFile = null;
    this.downloading.set('idle');
    this.current.set(LOADING);
    try {
      const state = await this.read(target);
      if (request === this.latest) {
        this.current.set(state);
      }
    } catch (error) {
      if (request === this.latest) {
        this.current.set(failureStateOf(error));
      }
    }
  }

  private async read(target: PreviewTarget): Promise<PreviewState> {
    const preview = await firstValueFrom(
      this.api
        .getDocumentPreview(target.projectId, target.documentId)
        .pipe(takeUntil(this.cancelled)),
    );
    if (preview.kind === 'Word' && preview.word !== null) {
      return { kind: 'word', preview: preview.word };
    }
    if (preview.kind === 'Text' && preview.text !== null) {
      return { kind: 'text', preview: preview.text };
    }
    if (preview.kind !== 'Pdf') {
      return { kind: 'error' };
    }
    const response = await firstValueFrom(
      this.api.getDocumentFile(target.projectId, target.documentId).pipe(takeUntil(this.cancelled)),
    );
    this.fetchedFile = response.body ?? new Blob();
    return { kind: 'pdf', file: this.fetchedFile };
  }
}
