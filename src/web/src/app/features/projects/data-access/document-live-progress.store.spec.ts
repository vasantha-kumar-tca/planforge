import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { FakeEventSources } from '../testing/fake-event-source.testing';
import { document, PROJECT_ID, progress } from '../testing/projects.testing';
import { DocumentAnnouncer } from './document-announcer.store';
import { EVENT_SOURCE_FACTORY } from './document-events.service';
import { DocumentLiveProgressStore } from './document-live-progress.store';
import { rowFromDocument } from './document-row';
import { DocumentRowsStore } from './document-rows.store';
import {
  documentFailedAnnouncement,
  documentGoneAnnouncement,
  documentReadyAnnouncement,
  liveProgressLostAnnouncement,
} from './projects-messages';

const DOCUMENT_URL = `/api/projects/${PROJECT_ID}/documents/doc-1`;

describe('DocumentLiveProgressStore', () => {
  let live: DocumentLiveProgressStore;
  let rows: DocumentRowsStore;
  let announcer: DocumentAnnouncer;
  let sources: FakeEventSources;
  let http: HttpTestingController;

  beforeEach(() => {
    sources = new FakeEventSources();
    TestBed.configureTestingModule({
      providers: [
        DocumentLiveProgressStore,
        DocumentRowsStore,
        DocumentAnnouncer,
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: EVENT_SOURCE_FACTORY, useValue: sources.factory },
      ],
    });
    live = TestBed.inject(DocumentLiveProgressStore);
    rows = TestBed.inject(DocumentRowsStore);
    announcer = TestBed.inject(DocumentAnnouncer);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
  });

  function storeRows(...statuses: Parameters<typeof document>[0][]): void {
    rows.replaceAll(statuses.map((overrides) => rowFromDocument(document(overrides))));
  }

  it('opens a stream only for documents that are still processing', () => {
    storeRows(
      { id: 'a', status: 'Ready' },
      { id: 'b', status: 'Extracting' },
      { id: 'c', status: 'Failed' },
    );

    live.watchProcessing(PROJECT_ID);

    expect(sources.opened.map((source) => source.url)).toEqual([
      `/api/projects/${PROJECT_ID}/documents/b/events`,
    ]);
  });

  it('shows each event on the row', () => {
    storeRows({ id: 'doc-1', status: 'Checking' });
    live.watch(PROJECT_ID, 'doc-1');

    sources
      .last()
      .emitProgress(progress({ documentId: 'doc-1', status: 'Extracting', percent: 40 }));

    expect(rows.find('doc-1')).toMatchObject({ stage: 'extracting', percent: 40 });
  });

  it('announces and closes the stream when the document is ready', () => {
    storeRows({ id: 'doc-1', status: 'Chunking', fileName: 'scope.md' });
    live.watch(PROJECT_ID, 'doc-1');

    sources.last().emitProgress(progress({ status: 'Ready', chunkCount: 7 }));

    expect(rows.find('doc-1')).toMatchObject({ stage: 'ready' });
    expect(announcer.message()).toBe(documentReadyAnnouncement('scope.md'));
    expect(announcer.message()).toBe('scope.md is ready.');
    expect(sources.last().closed).toBe(true);
  });

  it('announces the reason when the document fails', () => {
    storeRows({ id: 'doc-1', status: 'Extracting', fileName: 'scope.md' });
    live.watch(PROJECT_ID, 'doc-1');

    sources.last().emitProgress(
      progress({
        status: 'Failed',
        failure: { code: 'NotUtf8', message: 'The file is not UTF-8 text.' },
      }),
    );

    expect(rows.find('doc-1')?.failureMessage).toBe('The file is not UTF-8 text.');
    expect(announcer.message()).toBe(
      documentFailedAnnouncement('scope.md', 'The file is not UTF-8 text.'),
    );
  });

  it('marks the row as lost when the stream cannot be kept open', () => {
    storeRows({ id: 'doc-1', status: 'Checking', fileName: 'scope.md' });
    live.watch(PROJECT_ID, 'doc-1');

    sources.last().emitError(true);

    expect(rows.find('doc-1')?.liveProgress).toBe('lost');
    expect(announcer.message()).toBe(liveProgressLostAnnouncement('scope.md'));
  });

  it('closes a stream when it is stopped', () => {
    storeRows({ id: 'doc-1', status: 'Checking' });
    live.watch(PROJECT_ID, 'doc-1');

    live.stop('doc-1');

    expect(sources.last().closed).toBe(true);
  });

  it('closes every stream on stopAll', () => {
    storeRows({ id: 'a', status: 'Checking' }, { id: 'b', status: 'Queued' });
    live.watchProcessing(PROJECT_ID);

    live.stopAll();

    expect(sources.opened.every((source) => source.closed)).toBe(true);
  });

  it('closes every stream when the store is destroyed', () => {
    storeRows({ id: 'doc-1', status: 'Checking' });
    live.watch(PROJECT_ID, 'doc-1');

    TestBed.resetTestingModule();

    expect(sources.last().closed).toBe(true);
  });

  it('does not open a stream for a row that was never stored', () => {
    live.watch(PROJECT_ID, 'missing');

    expect(sources.opened).toHaveLength(0);
  });

  describe('refresh', () => {
    beforeEach(() => {
      storeRows({ id: 'doc-1', status: 'Checking', fileName: 'scope.md' });
    });

    it('reads the document again and follows it while it is processing', async () => {
      const refreshing = live.refresh(PROJECT_ID, 'doc-1');
      expect(rows.find('doc-1')?.liveProgress).toBe('refreshing');
      http.expectOne(DOCUMENT_URL).flush(document({ id: 'doc-1', status: 'Chunking' }));

      expect(await refreshing).toBe('refreshed');
      expect(rows.find('doc-1')).toMatchObject({ stage: 'chunking', liveProgress: 'live' });
      expect(sources.opened).toHaveLength(1);
    });

    it('does not open a stream for a document that has finished', async () => {
      const refreshing = live.refresh(PROJECT_ID, 'doc-1');
      http.expectOne(DOCUMENT_URL).flush(document({ id: 'doc-1', status: 'Ready' }));
      await refreshing;

      expect(rows.find('doc-1')?.stage).toBe('ready');
      expect(sources.opened).toHaveLength(0);
    });

    it('removes the row when the document no longer exists', async () => {
      const refreshing = live.refresh(PROJECT_ID, 'doc-1');
      http.expectOne(DOCUMENT_URL).flush(null, { status: 404, statusText: 'Not Found' });

      expect(await refreshing).toBe('removed');
      expect(rows.find('doc-1')).toBeUndefined();
      expect(announcer.message()).toBe(documentGoneAnnouncement('scope.md'));
    });

    it('says the refresh failed for any other error', async () => {
      const refreshing = live.refresh(PROJECT_ID, 'doc-1');
      http.expectOne(DOCUMENT_URL).flush(null, { status: 500, statusText: 'Error' });

      expect(await refreshing).toBe('failed');
      expect(rows.find('doc-1')?.liveProgress).toBe('refreshFailed');
    });

    it('fails for a row that was never stored', async () => {
      expect(await live.refresh(PROJECT_ID, 'missing')).toBe('failed');
    });
  });
});
