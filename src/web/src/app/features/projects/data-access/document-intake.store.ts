import { DestroyRef, Injectable, inject, signal } from '@angular/core';
import { nextUniqueId } from '../../../shared/ui/unique-id';
import { type RequirementsDocument } from '../models/document.model';
import { formatSize } from '../format-size';
import { DocumentAnnouncer } from './document-announcer.store';
import { DocumentLiveProgressStore } from './document-live-progress.store';
import { applyDocument, sizeOfSource, uploadingRow, type UploadSource } from './document-row';
import { DocumentRowsStore } from './document-rows.store';
import { classifyUploadError } from './project-errors';
import { ProjectFormStore } from './project-form.store';
import { ProjectsApiService } from './projects-api.service';
import {
  PASTE_ADDED_MESSAGE,
  documentFailedAnnouncement,
  uploadRejectedMessage,
  uploadStoppedAnnouncement,
  uploadTooLargeMessage,
  uploadingAnnouncement,
} from './projects-messages';
import { type UploadOutcome } from './projects-outcomes';

/** The name of every pasted document, until the API sends its own. */
const PASTED_TEXT_NAME = 'Pasted text';

/**
 * Adds documents to a project: each chosen file and each paste is one upload with its own row.
 * It keeps the messages for the upload control and the paste box, aborts uploads on request,
 * and hands an accepted document to the live progress store. Provided by the feature route.
 */
@Injectable()
export class DocumentIntakeStore {
  private readonly api = inject(ProjectsApiService);
  private readonly rows = inject(DocumentRowsStore);
  private readonly announcer = inject(DocumentAnnouncer);
  private readonly live = inject(DocumentLiveProgressStore);
  private readonly form = inject(ProjectFormStore);
  private readonly cancels = new Map<string, () => void>();

  private readonly fileMessagesState = signal<readonly string[]>([]);
  private readonly pasteMessageState = signal<string | null>(null);
  private readonly pastingState = signal(false);

  /** Problems with chosen files, each starting with the file name; shown at the upload control. */
  readonly fileMessages = this.fileMessagesState.asReadonly();
  /** The API's message for rejected pasted text; shown under the paste box. */
  readonly pasteMessage = this.pasteMessageState.asReadonly();
  readonly isPasting = this.pastingState.asReadonly();

  constructor() {
    inject(DestroyRef).onDestroy(() => {
      this.stopAllUploads();
    });
  }

  /** Starts one upload per file; a file over the size limit gets a message and no request. */
  addFiles(projectId: string, files: readonly File[]): void {
    const maxBytes = this.form.rules()?.maxFileBytes;
    const accepted = files.filter((file) => maxBytes === undefined || file.size <= maxBytes);
    this.fileMessagesState.set(
      files
        .filter((file) => !accepted.includes(file))
        .map((file) => uploadTooLargeMessage(file.name, formatSize(maxBytes ?? file.size))),
    );
    if (accepted.length === 0) {
      return;
    }
    this.announcer.announce(uploadingAnnouncement(accepted.map((file) => file.name)));
    for (const file of accepted) {
      void this.start(projectId, file.name, { kind: 'file', file });
    }
  }

  /** Uploads pasted text exactly as typed; resolves when the API accepted or refused it. */
  async addPastedText(projectId: string, text: string): Promise<UploadOutcome> {
    this.pasteMessageState.set(null);
    this.pastingState.set(true);
    const outcome = await this.start(projectId, PASTED_TEXT_NAME, { kind: 'text', text });
    this.pastingState.set(false);
    if (outcome === 'accepted') {
      this.announcer.announce(PASTE_ADDED_MESSAGE, 'success');
    }
    return outcome;
  }

  /** Drops the paste box's message once the person edits the text. */
  clearPasteMessage(): void {
    this.pasteMessageState.set(null);
  }

  /** Aborts an upload and removes its row. */
  cancelUpload(key: string): void {
    const row = this.rows.find(key);
    this.cancels.get(key)?.();
    this.rows.remove(key);
    if (row !== undefined) {
      this.announcer.announce(uploadStoppedAnnouncement(row.fileName));
    }
  }

  /** Removes a row that was never stored; there is nothing to delete on the server. */
  removeRow(key: string): void {
    this.rows.remove(key);
  }

  /** Sends the same file or text again from the same row. */
  retryUpload(projectId: string, key: string): void {
    const source = this.rows.find(key)?.retrySource;
    if (source === null || source === undefined) {
      return;
    }
    this.rows.update(key, (row) => ({
      ...row,
      stage: 'uploading',
      percent: 0,
      failureMessage: null,
      retrySource: null,
    }));
    void this.send(projectId, key, source);
  }

  private start(projectId: string, fileName: string, source: UploadSource): Promise<UploadOutcome> {
    const key = nextUniqueId('upload');
    this.rows.append(uploadingRow(key, fileName, sizeOfSource(source)));
    return this.send(projectId, key, source);
  }

  private send(projectId: string, key: string, source: UploadSource): Promise<UploadOutcome> {
    return new Promise((resolve) => {
      const finish = (outcome: UploadOutcome): void => {
        this.cancels.delete(key);
        resolve(outcome);
      };
      const upload = this.api.uploadDocument(projectId, source).subscribe({
        next: (event) => {
          if (event.kind === 'progress') {
            this.rows.update(key, (row) => ({ ...row, percent: event.percent }));
          } else {
            this.accept(projectId, key, event.document);
            finish('accepted');
          }
        },
        error: (error: unknown) => {
          finish(this.fail(key, source, error));
        },
      });
      this.cancels.set(key, () => {
        upload.unsubscribe();
        finish('cancelled');
      });
    });
  }

  private accept(projectId: string, key: string, document: RequirementsDocument): void {
    this.rows.update(key, (row) => applyDocument(row, document));
    this.live.watch(projectId, key);
  }

  private fail(key: string, source: UploadSource, error: unknown): UploadOutcome {
    const row = this.rows.find(key);
    const failure = classifyUploadError(error);
    if (failure.kind === 'rejected') {
      this.rows.remove(key);
      this.showRejection(row?.fileName ?? PASTED_TEXT_NAME, source, failure.message);
      return 'rejected';
    }
    this.rows.update(key, (current) => ({
      ...current,
      stage: 'failed',
      percent: null,
      failureMessage: failure.message,
      retrySource: failure.retryable ? source : null,
    }));
    this.announcer.announce(documentFailedAnnouncement(row?.fileName ?? '', failure.message));
    return 'failed';
  }

  private showRejection(fileName: string, source: UploadSource, message: string): void {
    if (source.kind === 'text') {
      this.pasteMessageState.set(message);
    } else {
      this.fileMessagesState.update((messages) => [
        ...messages,
        uploadRejectedMessage(fileName, message),
      ]);
    }
  }

  private stopAllUploads(): void {
    for (const cancel of [...this.cancels.values()]) {
      cancel();
    }
  }
}
