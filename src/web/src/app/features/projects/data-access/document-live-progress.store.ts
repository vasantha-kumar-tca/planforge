import { DestroyRef, Injectable, inject } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { firstValueFrom, type Subscription } from 'rxjs';
import { type DocumentProgressEvent } from '../models/document.model';
import { DocumentAnnouncer } from './document-announcer.store';
import { DocumentEventsService } from './document-events.service';
import { applyDocument, applyProgress, isProcessing } from './document-row';
import { DocumentRowsStore } from './document-rows.store';
import {
  documentFailedAnnouncement,
  documentGoneAnnouncement,
  documentReadyAnnouncement,
  liveProgressLostAnnouncement,
} from './projects-messages';
import { ProjectsApiService } from './projects-api.service';

/** How a status refresh ended: the page moves focus when the row went away. */
export type RefreshOutcome = 'refreshed' | 'removed' | 'failed';

/**
 * Keeps the rows of documents that are still processing in step with the API: one event stream
 * per row, closed when the row reaches Ready or Failed, is deleted, or the page is left.
 * When a stream is lost the row says so and offers a manual refresh. Provided by the route.
 */
@Injectable()
export class DocumentLiveProgressStore {
  private readonly api = inject(ProjectsApiService);
  private readonly events = inject(DocumentEventsService);
  private readonly rows = inject(DocumentRowsStore);
  private readonly announcer = inject(DocumentAnnouncer);
  private readonly streams = new Map<string, Subscription>();

  constructor() {
    inject(DestroyRef).onDestroy(() => {
      this.stopAll();
    });
  }

  /** Opens a stream for every stored row that is still being processed. */
  watchProcessing(projectId: string): void {
    for (const row of this.rows.rows()) {
      if (isProcessing(row)) {
        this.watch(projectId, row.key);
      }
    }
  }

  watch(projectId: string, key: string): void {
    const documentId = this.rows.find(key)?.documentId;
    if (documentId === null || documentId === undefined) {
      return;
    }
    this.stop(key);
    const stream = this.events.watch(projectId, documentId).subscribe({
      next: (event) => {
        this.applyEvent(key, event);
      },
      error: () => {
        this.markLost(key);
      },
      complete: () => {
        this.streams.delete(key);
      },
    });
    this.streams.set(key, stream);
  }

  stop(key: string): void {
    this.streams.get(key)?.unsubscribe();
    this.streams.delete(key);
  }

  stopAll(): void {
    for (const key of [...this.streams.keys()]) {
      this.stop(key);
    }
  }

  /** Reads the document again, then follows it live if it is still processing. */
  async refresh(projectId: string, key: string): Promise<RefreshOutcome> {
    const row = this.rows.find(key);
    const documentId = row?.documentId;
    if (row === undefined || documentId === null || documentId === undefined) {
      return 'failed';
    }
    this.rows.update(key, (current) => ({ ...current, liveProgress: 'refreshing' }));
    try {
      const document = await firstValueFrom(this.api.getDocument(projectId, documentId));
      this.rows.update(key, (current) => applyDocument(current, document));
      this.watchIfProcessing(projectId, key);
      return 'refreshed';
    } catch (error: unknown) {
      return this.failRefresh(key, row.fileName, error);
    }
  }

  private watchIfProcessing(projectId: string, key: string): void {
    const row = this.rows.find(key);
    if (row !== undefined && isProcessing(row)) {
      this.watch(projectId, key);
    }
  }

  private failRefresh(key: string, fileName: string, error: unknown): RefreshOutcome {
    if (error instanceof HttpErrorResponse && error.status === 404) {
      this.stop(key);
      this.rows.remove(key);
      this.announcer.announce(documentGoneAnnouncement(fileName));
      return 'removed';
    }
    this.rows.update(key, (current) => ({ ...current, liveProgress: 'refreshFailed' }));
    return 'failed';
  }

  private applyEvent(key: string, event: DocumentProgressEvent): void {
    const row = this.rows.find(key);
    if (row === undefined) {
      return;
    }
    this.rows.update(key, (current) => applyProgress(current, event));
    if (event.status === 'Ready') {
      this.announcer.announce(documentReadyAnnouncement(row.fileName, event.chunkCount), 'success');
    } else if (event.status === 'Failed') {
      this.announcer.announce(
        documentFailedAnnouncement(row.fileName, event.failure?.message ?? ''),
      );
    }
  }

  private markLost(key: string): void {
    const row = this.rows.find(key);
    this.streams.delete(key);
    if (row === undefined) {
      return;
    }
    this.rows.update(key, (current) => ({ ...current, liveProgress: 'lost' }));
    this.announcer.announce(liveProgressLostAnnouncement(row.fileName));
  }
}
