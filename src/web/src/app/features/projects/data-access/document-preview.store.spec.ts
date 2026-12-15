import { HttpStatusCode, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { FileDownload } from '../../../core/files/file-download';
import { type DocumentPreview } from '../models/document-preview.model';
import { PROJECT_ID } from '../testing/projects.testing';
import { PREVIEW_UNSUPPORTED_FALLBACK } from './document-preview-messages';
import { DocumentPreviewStore, type PreviewTarget } from './document-preview.store';

const TARGET: PreviewTarget = { projectId: PROJECT_ID, documentId: 'd1', fileName: 'scope.pdf' };
const BASE = `/api/projects/${PROJECT_ID}/documents/d1`;

const WORD: DocumentPreview = {
  documentId: 'd1',
  fileName: 'scope.docx',
  kind: 'Word',
  word: { blocks: [], isTruncated: true },
  text: null,
};
const TEXT: DocumentPreview = {
  documentId: 'd1',
  fileName: 'notes.md',
  kind: 'Text',
  word: null,
  text: { text: '# Title', isTruncated: false },
};
const PDF: DocumentPreview = {
  documentId: 'd1',
  fileName: 'scope.pdf',
  kind: 'Pdf',
  word: null,
  text: null,
};

describe('DocumentPreviewStore', () => {
  let store: DocumentPreviewStore;
  let http: HttpTestingController;
  const save = vi.fn<(blob: Blob, fileName: string) => void>();

  beforeEach(() => {
    save.mockReset();
    TestBed.configureTestingModule({
      providers: [
        DocumentPreviewStore,
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: FileDownload, useValue: { save } },
      ],
    });
    store = TestBed.inject(DocumentPreviewStore);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
  });

  function pdfBlob(): Blob {
    return new Blob(['%PDF'], { type: 'application/pdf' });
  }

  async function openPdf(): Promise<void> {
    const opening = store.open(TARGET);
    http.expectOne(`${BASE}/preview`).flush(PDF);
    await vi.waitFor(() => {
      http.expectOne(`${BASE}/file`).flush(pdfBlob());
    });
    await opening;
  }

  it('starts closed with nothing to download', () => {
    expect(store.state()).toEqual({ kind: 'closed' });
    expect(store.isOpen()).toBe(false);
    expect(store.canDownload()).toBe(false);
  });

  it('shows loading, without Download, while the preview is read', () => {
    void store.open(TARGET);

    expect(store.state()).toEqual({ kind: 'loading' });
    expect(store.isOpen()).toBe(true);
    expect(store.fileName()).toBe('scope.pdf');
    expect(store.canDownload()).toBe(false);
    http.expectOne(`${BASE}/preview`);
  });

  it('shows Word content from the preview', async () => {
    const opening = store.open(TARGET);
    http.expectOne(`${BASE}/preview`).flush(WORD);
    await opening;

    expect(store.state()).toEqual({ kind: 'word', preview: WORD.word });
    expect(store.canDownload()).toBe(true);
  });

  it('shows text from the preview without asking for the file', async () => {
    const opening = store.open(TARGET);
    http.expectOne(`${BASE}/preview`).flush(TEXT);
    await opening;

    expect(store.state()).toEqual({ kind: 'text', preview: TEXT.text });
  });

  it('fetches the file for a PDF and keeps the Blob', async () => {
    await openPdf();

    const state = store.state();
    expect(state.kind).toBe('pdf');
    expect(state.kind === 'pdf' && state.file.size).toBe(4);
  });

  it('says the document is not available when the preview is 404', async () => {
    const opening = store.open(TARGET);
    http
      .expectOne(`${BASE}/preview`)
      .flush(
        { title: 'x', status: 404, code: 'Documents.FileMissing' },
        { status: 404, statusText: 'Not Found' },
      );
    await opening;

    expect(store.state()).toEqual({ kind: 'notAvailable' });
    expect(store.canDownload()).toBe(false);
  });

  it('says the document is not available when the file is 404 after the preview', async () => {
    const opening = store.open(TARGET);
    http.expectOne(`${BASE}/preview`).flush(PDF);
    await vi.waitFor(() => {
      http.expectOne(`${BASE}/file`).flush(new Blob(), { status: 404, statusText: 'Not Found' });
    });
    await opening;

    expect(store.state()).toEqual({ kind: 'notAvailable' });
  });

  it('shows the API reason for a file that cannot be previewed, and keeps Download', async () => {
    const opening = store.open(TARGET);
    http
      .expectOne(`${BASE}/preview`)
      .flush(
        { title: 'x', status: 422, detail: 'Only PDF, Word and text files can be previewed.' },
        { status: HttpStatusCode.UnprocessableEntity, statusText: 'Unprocessable' },
      );
    await opening;

    expect(store.state()).toEqual({
      kind: 'unsupported',
      message: 'Only PDF, Word and text files can be previewed.',
    });
    expect(store.canDownload()).toBe(true);
  });

  it('uses a default reason when the 422 carries no detail', async () => {
    const opening = store.open(TARGET);
    http.expectOne(`${BASE}/preview`).flush('bad', { status: 422, statusText: 'Unprocessable' });
    await opening;

    expect(store.state()).toEqual({ kind: 'unsupported', message: PREVIEW_UNSUPPORTED_FALLBACK });
  });

  it.each([500, 0])('shows an error with Download for status %s', async (status) => {
    const opening = store.open(TARGET);
    http.expectOne(`${BASE}/preview`).flush('x', { status, statusText: 'Error' });
    await opening;

    expect(store.state()).toEqual({ kind: 'error' });
    expect(store.canDownload()).toBe(true);
  });

  it('reads the preview again on retry', async () => {
    const opening = store.open(TARGET);
    http.expectOne(`${BASE}/preview`).flush('x', { status: 500, statusText: 'Error' });
    await opening;

    const retrying = store.retry();
    expect(store.state()).toEqual({ kind: 'loading' });
    http.expectOne(`${BASE}/preview`).flush(TEXT);
    await retrying;

    expect(store.state().kind).toBe('text');
  });

  it('turns a PDF that pdf.js cannot open into an error', async () => {
    await openPdf();

    store.pdfFailed();

    expect(store.state()).toEqual({ kind: 'error' });
  });

  it('cancels the request in flight when closed, and ignores a late answer', async () => {
    const opening = store.open(TARGET);
    const request = http.expectOne(`${BASE}/preview`);

    store.close();
    await opening;

    expect(request.cancelled).toBe(true);
    expect(store.state()).toEqual({ kind: 'closed' });
    expect(store.isOpen()).toBe(false);
  });

  describe('download', () => {
    it('reuses the PDF that was already fetched, under the file name it was opened with', async () => {
      await openPdf();

      await store.download();

      expect(save).toHaveBeenCalledOnce();
      expect(save.mock.calls[0]?.[1]).toBe('scope.pdf');
      http.expectNone(`${BASE}/file`);
    });

    it('fetches the file for Word and names it from Content-Disposition', async () => {
      const opening = store.open(TARGET);
      http.expectOne(`${BASE}/preview`).flush(WORD);
      await opening;

      const downloading = store.download();
      expect(store.downloadState()).toBe('busy');
      http.expectOne(`${BASE}/file`).flush(new Blob(['x']), {
        headers: { 'Content-Disposition': "attachment; filename*=UTF-8''Pasted%20text.txt" },
      });
      await downloading;

      expect(save.mock.calls[0]?.[1]).toBe('Pasted text.txt');
      expect(store.downloadState()).toBe('idle');
    });

    it('falls back to the name given to open when the header is missing', async () => {
      const opening = store.open(TARGET);
      http.expectOne(`${BASE}/preview`).flush(TEXT);
      await opening;

      const downloading = store.download();
      http.expectOne(`${BASE}/file`).flush(new Blob(['x']));
      await downloading;

      expect(save.mock.calls[0]?.[1]).toBe('scope.pdf');
    });

    it('reports a failed download and allows another try', async () => {
      const opening = store.open(TARGET);
      http.expectOne(`${BASE}/preview`).flush(TEXT);
      await opening;

      const downloading = store.download();
      http.expectOne(`${BASE}/file`).flush(new Blob(['x']), { status: 500, statusText: 'Error' });
      await downloading;

      expect(store.downloadState()).toBe('failed');
      expect(save).not.toHaveBeenCalled();
      expect(store.state().kind).toBe('text');
    });

    it('ignores a second press while the first is running', async () => {
      const opening = store.open(TARGET);
      http.expectOne(`${BASE}/preview`).flush(TEXT);
      await opening;

      const first = store.download();
      await store.download();
      http.expectOne(`${BASE}/file`).flush(new Blob(['x']));
      await first;

      expect(save).toHaveBeenCalledOnce();
    });
  });
});
