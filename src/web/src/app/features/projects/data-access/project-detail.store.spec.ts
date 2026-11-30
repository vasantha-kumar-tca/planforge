import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { FakeEventSources } from '../testing/fake-event-source.testing';
import { detail, document, PROJECT_ID } from '../testing/projects.testing';
import { DocumentAnnouncer } from './document-announcer.store';
import { EVENT_SOURCE_FACTORY } from './document-events.service';
import { DocumentLiveProgressStore } from './document-live-progress.store';
import { DocumentRowsStore } from './document-rows.store';
import { ProjectDetailStore } from './project-detail.store';
import {
  documentAlreadyDeletedMessage,
  documentDeleteFailedMessage,
  documentDeletedAnnouncement,
  projectSavedMessage,
} from './projects-messages';

const PROJECT_URL = `/api/projects/${PROJECT_ID}`;
const DOCUMENT_URL = `${PROJECT_URL}/documents/doc-1`;

describe('ProjectDetailStore', () => {
  let store: ProjectDetailStore;
  let rows: DocumentRowsStore;
  let announcer: DocumentAnnouncer;
  let sources: FakeEventSources;
  let http: HttpTestingController;

  beforeEach(() => {
    sources = new FakeEventSources();
    TestBed.configureTestingModule({
      providers: [
        ProjectDetailStore,
        DocumentRowsStore,
        DocumentLiveProgressStore,
        DocumentAnnouncer,
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: EVENT_SOURCE_FACTORY, useValue: sources.factory },
      ],
    });
    store = TestBed.inject(ProjectDetailStore);
    rows = TestBed.inject(DocumentRowsStore);
    announcer = TestBed.inject(DocumentAnnouncer);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
  });

  async function loadWith(...documents: ReturnType<typeof document>[]): Promise<void> {
    const loading = store.load(PROJECT_ID);
    http.expectOne(PROJECT_URL).flush(detail(documents));
    await loading;
  }

  it('loads the project and puts its documents in the rows', async () => {
    await loadWith(document({ id: 'doc-1' }), document({ id: 'doc-2' }));

    expect(store.loadStatus()).toBe('loaded');
    expect(store.project()?.name).toBe('Payments revamp');
    expect(rows.rows().map((row) => row.key)).toEqual(['doc-1', 'doc-2']);
  });

  it('is loading while the request is open', () => {
    void store.load(PROJECT_ID);

    expect(store.loadStatus()).toBe('loading');
    http.expectOne(PROJECT_URL).flush(detail());
  });

  it('follows the documents that are still processing', async () => {
    await loadWith(
      document({ id: 'doc-1', status: 'Ready' }),
      document({ id: 'doc-2', status: 'Chunking' }),
    );

    expect(sources.opened.map((source) => source.url)).toEqual([
      `${DOCUMENT_URL.replace('doc-1', 'doc-2')}/events`,
    ]);
  });

  it('reports a project that does not exist', async () => {
    const loading = store.load(PROJECT_ID);
    http.expectOne(PROJECT_URL).flush(null, { status: 404, statusText: 'Not Found' });
    await loading;

    expect(store.loadStatus()).toBe('notFound');
  });

  it('reports a failed load', async () => {
    const loading = store.load(PROJECT_ID);
    http.expectOne(PROJECT_URL).flush(null, { status: 500, statusText: 'Error' });
    await loading;

    expect(store.loadStatus()).toBe('failed');
  });

  it('shows a saved project and announces it', async () => {
    await loadWith();

    store.applySaved(detail([], { name: 'Renamed', durationWeeks: 30 }));

    expect(store.project()).toMatchObject({ name: 'Renamed', durationWeeks: 30 });
    expect(announcer.message()).toBe(projectSavedMessage('Renamed'));
  });

  describe('deleting a document', () => {
    beforeEach(async () => {
      await loadWith(document({ id: 'doc-1', status: 'Chunking', fileName: 'scope.md' }));
    });

    it('stops the stream, removes the row and announces it', async () => {
      const deleting = store.deleteDocument('doc-1');
      expect(store.isDeleting()).toBe(true);
      http.expectOne(DOCUMENT_URL).flush(null, { status: 204, statusText: 'No Content' });

      expect(await deleting).toBe('deleted');
      expect(rows.rows()).toEqual([]);
      expect(sources.last().closed).toBe(true);
      expect(announcer.message()).toBe(documentDeletedAnnouncement('scope.md'));
      expect(store.isDeleting()).toBe(false);
    });

    it('removes the row when the document was already deleted', async () => {
      const deleting = store.deleteDocument('doc-1');
      http.expectOne(DOCUMENT_URL).flush(null, { status: 404, statusText: 'Not Found' });

      expect(await deleting).toBe('alreadyGone');
      expect(rows.rows()).toEqual([]);
      expect(announcer.message()).toBe(documentAlreadyDeletedMessage('scope.md'));
    });

    it('keeps the row, follows it again and says so when the delete fails', async () => {
      const deleting = store.deleteDocument('doc-1');
      http.expectOne(DOCUMENT_URL).flush(null, { status: 500, statusText: 'Error' });

      expect(await deleting).toBe('failed');
      expect(rows.rows()).toHaveLength(1);
      expect(store.deleteError()).toBe(documentDeleteFailedMessage('scope.md'));
      expect(sources.opened).toHaveLength(2);
      expect(sources.last().closed).toBe(false);

      store.clearDeleteError();
      expect(store.deleteError()).toBeNull();
    });

    it('treats an unknown row as already gone without a request', async () => {
      expect(await store.deleteDocument('missing')).toBe('alreadyGone');
    });
  });
});
