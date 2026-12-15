import { HttpEventType, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { type Observable } from 'rxjs';
import { document as storedDocument, PROJECT_ID } from '../testing/projects.testing';
import { ProjectsApiService, type UploadEvent } from './projects-api.service';

const BASE = `/api/projects/${PROJECT_ID}`;

describe('ProjectsApiService', () => {
  let api: ProjectsApiService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    api = TestBed.inject(ProjectsApiService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
  });

  const reads: readonly (readonly [string, () => Observable<unknown>, string, string])[] = [
    ['lists projects', () => api.listProjects(), 'GET', '/api/projects'],
    ['reads the rules', () => api.getRules(), 'GET', '/api/projects/rules'],
    ['reads a project', () => api.getProject(PROJECT_ID), 'GET', BASE],
    ['deletes a project', () => api.deleteProject(PROJECT_ID), 'DELETE', BASE],
    ['reads a document', () => api.getDocument(PROJECT_ID, 'd1'), 'GET', `${BASE}/documents/d1`],
    [
      'reads what a document previews as',
      () => api.getDocumentPreview(PROJECT_ID, 'd1'),
      'GET',
      `${BASE}/documents/d1/preview`,
    ],
    [
      'deletes a document',
      () => api.deleteDocument(PROJECT_ID, 'd1'),
      'DELETE',
      `${BASE}/documents/d1`,
    ],
  ];

  it.each(reads)('%s with %s %s', (_name, call, method, url) => {
    call().subscribe();

    const request = http.expectOne(url);

    expect(request.request.method).toBe(method);
    request.flush(null);
  });

  it('reads the original file as a Blob with its response headers', () => {
    let body: Blob | null = null;
    let disposition: string | null = null;

    api.getDocumentFile(PROJECT_ID, 'd1').subscribe((response) => {
      body = response.body;
      disposition = response.headers.get('Content-Disposition');
    });
    const request = http.expectOne(`${BASE}/documents/d1/file`);
    request.flush(new Blob(['%PDF']), {
      headers: { 'Content-Disposition': 'attachment; filename="a.pdf"' },
    });

    expect(request.request.method).toBe('GET');
    expect(request.request.responseType).toBe('blob');
    expect(body).toBeInstanceOf(Blob);
    expect(disposition).toBe('attachment; filename="a.pdf"');
  });

  it('creates a project with POST and the draft as the body', () => {
    const draft = { name: 'Payments revamp', durationWeeks: null };
    api.createProject(draft).subscribe();

    const request = http.expectOne('/api/projects');

    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual(draft);
    request.flush(null);
  });

  it('updates a project with PUT and the draft as the body', () => {
    const draft = { name: 'Payments revamp', durationWeeks: 12 };
    api.updateProject(PROJECT_ID, draft).subscribe();

    const request = http.expectOne(BASE);

    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual(draft);
    request.flush(null);
  });

  describe('uploadDocument', () => {
    it('sends a file as raw bytes with its name in the query', () => {
      const file = new File(['text'], 'scope v2.md');
      api.uploadDocument(PROJECT_ID, { kind: 'file', file }).subscribe();

      const request = http.expectOne(`${BASE}/documents?fileName=scope%20v2.md`);

      expect(request.request.method).toBe('POST');
      expect(request.request.body).toBe(file);
      expect(request.request.headers.get('Content-Type')).toBe('application/octet-stream');
      request.flush(null);
    });

    it('sends pasted text as text/plain with no fileName', () => {
      api.uploadDocument(PROJECT_ID, { kind: 'text', text: '# Scope\n' }).subscribe();

      const request = http.expectOne(`${BASE}/documents`);

      expect(request.request.body).toBe('# Scope\n');
      expect(request.request.headers.get('Content-Type')).toBe('text/plain');
      request.flush(null);
    });

    it('reports the percentage, then the stored document', () => {
      const events: UploadEvent[] = [];
      api
        .uploadDocument(PROJECT_ID, { kind: 'file', file: new File(['text'], 'a.md') })
        .subscribe((event) => events.push(event));

      const request = http.expectOne(`${BASE}/documents?fileName=a.md`);
      request.event({ type: HttpEventType.UploadProgress, loaded: 25, total: 100 });
      request.flush(storedDocument({ status: 'Queued' }), { status: 202, statusText: 'Accepted' });

      expect(events).toEqual([
        { kind: 'progress', percent: 25 },
        { kind: 'accepted', document: storedDocument({ status: 'Queued' }) },
      ]);
    });

    it('aborts the request when the subscriber leaves', () => {
      const subscription = api
        .uploadDocument(PROJECT_ID, { kind: 'file', file: new File(['text'], 'a.md') })
        .subscribe();
      const request = http.expectOne(`${BASE}/documents?fileName=a.md`);

      subscription.unsubscribe();

      expect(request.cancelled).toBe(true);
    });
  });
});
