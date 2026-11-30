import { Injectable, InjectionToken, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { type DocumentProgressEvent } from '../models/document.model';

/** After this many failed connection attempts in a row the stream is given up as lost. */
export const MAX_RECONNECT_FAILURES = 3;

/** The `readyState` of an event source the browser will not reconnect. */
const EVENT_SOURCE_CLOSED = 2;

const PROGRESS_EVENT = 'progress';
const ERROR_EVENT = 'error';

/** The part of `EventSource` this service uses, so a spec can supply a fake. */
export interface EventSourceLike {
  readonly readyState: number;
  addEventListener(type: string, listener: (event: MessageEvent<string>) => void): void;
  close(): void;
}

export const EVENT_SOURCE_FACTORY = new InjectionToken<(url: string) => EventSourceLike>(
  'EVENT_SOURCE_FACTORY',
  { providedIn: 'root', factory: () => (url) => new EventSource(url) },
);

/** The live stream ended without a Ready or Failed event, or could not be kept open. */
export class DocumentStreamLostError extends Error {
  constructor() {
    super('The live progress stream was lost.');
    this.name = 'DocumentStreamLostError';
  }
}

function isDocumentProgressEvent(value: unknown): value is DocumentProgressEvent {
  return (
    typeof value === 'object' &&
    value !== null &&
    'documentId' in value &&
    typeof value.documentId === 'string' &&
    'status' in value &&
    typeof value.status === 'string'
  );
}

function parseProgress(data: string): DocumentProgressEvent | null {
  try {
    const parsed: unknown = JSON.parse(data);
    return isDocumentProgressEvent(parsed) ? parsed : null;
  } catch {
    return null;
  }
}

function isTerminal(event: DocumentProgressEvent): boolean {
  return event.status === 'Ready' || event.status === 'Failed';
}

/**
 * Wraps the server-sent events of one document as an Observable. It completes after a Ready or
 * Failed event, errors with {@link DocumentStreamLostError} when the stream cannot be kept
 * open, and closes the connection when the subscriber goes away.
 */
@Injectable({ providedIn: 'root' })
export class DocumentEventsService {
  private readonly createSource = inject(EVENT_SOURCE_FACTORY);

  watch(projectId: string, documentId: string): Observable<DocumentProgressEvent> {
    const url = `/api/projects/${projectId}/documents/${documentId}/events`;
    return new Observable<DocumentProgressEvent>((subscriber) => {
      const source = this.createSource(url);
      let consecutiveFailures = 0;
      source.addEventListener(PROGRESS_EVENT, (message) => {
        consecutiveFailures = 0;
        const event = parseProgress(message.data);
        if (event === null) {
          return;
        }
        subscriber.next(event);
        if (isTerminal(event)) {
          subscriber.complete();
        }
      });
      source.addEventListener(ERROR_EVENT, () => {
        consecutiveFailures += 1;
        if (
          source.readyState === EVENT_SOURCE_CLOSED ||
          consecutiveFailures >= MAX_RECONNECT_FAILURES
        ) {
          subscriber.error(new DocumentStreamLostError());
        }
      });
      return () => {
        source.close();
      };
    });
  }
}
