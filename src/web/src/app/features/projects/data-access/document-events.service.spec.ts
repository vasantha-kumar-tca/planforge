import { TestBed } from '@angular/core/testing';
import { type DocumentProgressEvent } from '../models/document.model';
import { FakeEventSources } from '../testing/fake-event-source.testing';
import { progress } from '../testing/projects.testing';
import {
  DocumentEventsService,
  DocumentStreamLostError,
  EVENT_SOURCE_FACTORY,
  MAX_RECONNECT_FAILURES,
} from './document-events.service';

describe('DocumentEventsService', () => {
  let sources: FakeEventSources;
  let service: DocumentEventsService;
  let received: DocumentProgressEvent[];
  let completed: boolean;
  let failure: unknown;

  function watch(): void {
    service.watch('p1', 'd1').subscribe({
      next: (event) => received.push(event),
      complete: () => {
        completed = true;
      },
      error: (error: unknown) => {
        failure = error;
      },
    });
  }

  beforeEach(() => {
    sources = new FakeEventSources();
    TestBed.configureTestingModule({
      providers: [{ provide: EVENT_SOURCE_FACTORY, useValue: sources.factory }],
    });
    service = TestBed.inject(DocumentEventsService);
    received = [];
    completed = false;
    failure = null;
  });

  it('opens the document events URL', () => {
    watch();

    expect(sources.last().url).toBe('/api/projects/p1/documents/d1/events');
  });

  it('passes each progress event on', () => {
    watch();

    sources.last().emitProgress(progress({ status: 'Extracting', percent: 40 }));

    expect(received).toEqual([progress({ status: 'Extracting', percent: 40 })]);
    expect(completed).toBe(false);
  });

  it.each(['Ready', 'Failed'] as const)('completes and closes after a %s event', (status) => {
    watch();

    sources.last().emitProgress(progress({ status }));

    expect(completed).toBe(true);
    expect(sources.last().closed).toBe(true);
  });

  it('ignores data that is not a progress event', () => {
    watch();

    sources.last().emitRaw('not json');
    sources.last().emitRaw('{"status":1}');

    expect(received).toEqual([]);
  });

  it('keeps waiting through a failed connection that the browser retries', () => {
    watch();

    sources.last().emitError();

    expect(failure).toBeNull();
    expect(sources.last().closed).toBe(false);
  });

  it('gives up after the allowed number of failures in a row', () => {
    watch();

    for (let attempt = 0; attempt < MAX_RECONNECT_FAILURES; attempt += 1) {
      sources.last().emitError();
    }

    expect(failure).toBeInstanceOf(DocumentStreamLostError);
    expect(sources.last().closed).toBe(true);
  });

  it('counts only failures in a row: an event resets the count', () => {
    watch();

    sources.last().emitError();
    sources.last().emitError();
    sources.last().emitProgress(progress());
    sources.last().emitError();
    sources.last().emitError();

    expect(failure).toBeNull();
  });

  it('gives up at once when the browser will not reconnect', () => {
    watch();

    sources.last().emitError(true);

    expect(failure).toBeInstanceOf(DocumentStreamLostError);
  });

  it('closes the connection when the subscriber leaves', () => {
    const subscription = service.watch('p1', 'd1').subscribe();

    subscription.unsubscribe();

    expect(sources.last().closed).toBe(true);
  });
});
