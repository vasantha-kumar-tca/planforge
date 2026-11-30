import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { FakeEventSources } from '../testing/fake-event-source.testing';
import { document, PROJECT_ID, rules } from '../testing/projects.testing';
import { formatSize } from '../format-size';
import { DocumentAnnouncer } from './document-announcer.store';
import { EVENT_SOURCE_FACTORY } from './document-events.service';
import { DocumentIntakeStore } from './document-intake.store';
import { DocumentLiveProgressStore } from './document-live-progress.store';
import { DocumentRowsStore } from './document-rows.store';
import { ProjectFormStore } from './project-form.store';
import {
  PASTE_ADDED_MESSAGE,
  UPLOAD_NETWORK_MESSAGE,
  uploadRejectedMessage,
  uploadStoppedAnnouncement,
  uploadTooLargeMessage,
  uploadingAnnouncement,
} from './projects-messages';

const UPLOADS_URL = `/api/projects/${PROJECT_ID}/documents`;
const isUpload = (request: { url: string }): boolean => request.url === UPLOADS_URL;

function rejection(
  detail: string,
  status: number,
): [object, { status: number; statusText: string }] {
  return [
    { title: 'Rejected', status, detail },
    { status, statusText: 'Rejected' },
  ];
}

describe('DocumentIntakeStore', () => {
  let intake: DocumentIntakeStore;
  let rows: DocumentRowsStore;
  let announcer: DocumentAnnouncer;
  let sources: FakeEventSources;
  let http: HttpTestingController;

  beforeEach(async () => {
    sources = new FakeEventSources();
    TestBed.configureTestingModule({
      providers: [
        DocumentIntakeStore,
        DocumentRowsStore,
        DocumentLiveProgressStore,
        DocumentAnnouncer,
        ProjectFormStore,
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: EVENT_SOURCE_FACTORY, useValue: sources.factory },
      ],
    });
    intake = TestBed.inject(DocumentIntakeStore);
    rows = TestBed.inject(DocumentRowsStore);
    announcer = TestBed.inject(DocumentAnnouncer);
    http = TestBed.inject(HttpTestingController);

    const loading = TestBed.inject(ProjectFormStore).loadRules();
    http.expectOne('/api/projects/rules').flush(rules);
    await loading;
  });

  afterEach(() => {
    http.verify();
  });

  function file(name: string, size = 10): File {
    return new File([new Uint8Array(size)], name);
  }

  describe('adding files', () => {
    it('adds an uploading row per file and announces them', () => {
      intake.addFiles(PROJECT_ID, [file('a.txt'), file('b.md')]);

      expect(rows.rows().map((row) => [row.fileName, row.stage])).toEqual([
        ['a.txt', 'uploading'],
        ['b.md', 'uploading'],
      ]);
      expect(announcer.message()).toBe(uploadingAnnouncement(['a.txt', 'b.md']));
      expect(http.match(isUpload)).toHaveLength(2);
    });

    it('sends no request for a file over the limit and says so', () => {
      intake.addFiles(PROJECT_ID, [file('big.txt', rules.maxFileBytes + 1)]);

      expect(rows.rows()).toEqual([]);
      expect(intake.fileMessages()).toEqual([
        uploadTooLargeMessage('big.txt', formatSize(rules.maxFileBytes)),
      ]);
      http.expectNone(isUpload);
    });

    it('still uploads the other files of the same drop', () => {
      intake.addFiles(PROJECT_ID, [file('big.txt', rules.maxFileBytes + 1), file('ok.txt')]);

      expect(rows.rows().map((row) => row.fileName)).toEqual(['ok.txt']);
      expect(intake.fileMessages()).toHaveLength(1);
      http.expectOne(isUpload).flush(document());
    });

    it('turns an accepted row into the stored document and follows it', () => {
      intake.addFiles(PROJECT_ID, [file('a.txt')]);
      const key = rows.rows().at(0)?.key ?? '';

      http.expectOne(isUpload).flush(document({ id: 'doc-9', status: 'Queued' }));

      expect(rows.find(key)).toMatchObject({ documentId: 'doc-9', stage: 'queued' });
      expect(sources.last().url).toBe(`${UPLOADS_URL}/doc-9/events`);
    });

    it('leaves no row and shows the API message when the server rejects the file', () => {
      intake.addFiles(PROJECT_ID, [file('a.txt')]);
      const [body, options] = rejection('The file is empty.', 400);

      http.expectOne(isUpload).flush(body, options);

      expect(rows.rows()).toEqual([]);
      expect(intake.fileMessages()).toEqual([uploadRejectedMessage('a.txt', 'The file is empty.')]);
    });

    it('turns a lost connection into a Failed row that can be retried', () => {
      intake.addFiles(PROJECT_ID, [file('a.txt')]);
      const key = rows.rows().at(0)?.key ?? '';

      http.expectOne(isUpload).error(new ProgressEvent('error'));

      expect(rows.find(key)).toMatchObject({
        stage: 'failed',
        failureMessage: UPLOAD_NETWORK_MESSAGE,
      });
      expect(rows.find(key)?.retrySource).not.toBeNull();
    });
  });

  describe('retrying and cancelling', () => {
    function failFirstUpload(): string {
      intake.addFiles(PROJECT_ID, [file('a.txt')]);
      const key = rows.rows().at(0)?.key ?? '';
      http.expectOne(isUpload).error(new ProgressEvent('error'));
      return key;
    }

    it('sends the same file again from the same row', () => {
      const key = failFirstUpload();

      intake.retryUpload(PROJECT_ID, key);

      expect(rows.find(key)).toMatchObject({
        stage: 'uploading',
        percent: 0,
        failureMessage: null,
      });
      http.expectOne(isUpload).flush(document({ id: 'doc-2', status: 'Queued' }));
      expect(rows.find(key)?.documentId).toBe('doc-2');
    });

    it('ignores a retry for a row with nothing to resend', () => {
      intake.retryUpload(PROJECT_ID, 'missing');

      http.expectNone(isUpload);
    });

    it('aborts the request, removes the row and announces it', () => {
      intake.addFiles(PROJECT_ID, [file('a.txt')]);
      const key = rows.rows().at(0)?.key ?? '';
      const request = http.expectOne(isUpload);

      intake.cancelUpload(key);

      expect(request.cancelled).toBe(true);
      expect(rows.rows()).toEqual([]);
      expect(announcer.message()).toContain(uploadStoppedAnnouncement('a.txt'));
    });

    it('removes a row that never reached the server', () => {
      const key = failFirstUpload();

      intake.removeRow(key);

      expect(rows.rows()).toEqual([]);
    });

    it('aborts running uploads when the store is destroyed', () => {
      intake.addFiles(PROJECT_ID, [file('a.txt')]);
      const request = http.expectOne(isUpload);

      TestBed.resetTestingModule();

      expect(request.cancelled).toBe(true);
    });
  });

  describe('pasting text', () => {
    it('uploads the text as typed and announces it when accepted', async () => {
      const pasting = intake.addPastedText(PROJECT_ID, '# Scope');
      expect(intake.isPasting()).toBe(true);
      const request = http.expectOne(isUpload);
      expect(request.request.body).toBe('# Scope');
      request.flush(document({ source: 'Pasted', status: 'Queued' }));

      expect(await pasting).toBe('accepted');
      expect(intake.isPasting()).toBe(false);
      expect(announcer.message()).toBe(PASTE_ADDED_MESSAGE);
    });

    it('shows the API message under the paste box when the text is refused', async () => {
      const pasting = intake.addPastedText(PROJECT_ID, '   ');
      const [body, options] = rejection('The text is empty.', 400);
      http.expectOne(isUpload).flush(body, options);

      expect(await pasting).toBe('rejected');
      expect(intake.pasteMessage()).toBe('The text is empty.');
      expect(rows.rows()).toEqual([]);
    });

    it('forgets the message once the person edits the text', async () => {
      const pasting = intake.addPastedText(PROJECT_ID, ' ');
      const [body, options] = rejection('The text is empty.', 400);
      http.expectOne(isUpload).flush(body, options);
      await pasting;

      intake.clearPasteMessage();

      expect(intake.pasteMessage()).toBeNull();
    });
  });
});
