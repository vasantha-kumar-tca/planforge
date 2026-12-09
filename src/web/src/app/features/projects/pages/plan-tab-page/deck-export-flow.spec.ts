import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { FileDownload } from '../../../../core/files/file-download';
import { ToastService } from '../../../../core/toast/toast.service';
import { DocumentAnnouncer } from '../../data-access/document-announcer.store';
import { PlanStore } from '../../data-access/plan.store';
import { DECK_FALLBACK_NOTICE, DeckExportFlow, deckToneOf } from './deck-export-flow';

const URL = '/api/projects/p1/plan-versions/v1/deck';
const NAME = 'attachment; filename="atlas-v1-executive.pptx"';

describe('DeckExportFlow', () => {
  const save = vi.fn<(blob: Blob, fileName: string) => void>();
  let flow: DeckExportFlow;
  let http: HttpTestingController;

  beforeEach(() => {
    save.mockReset();
    TestBed.configureTestingModule({
      providers: [
        DeckExportFlow,
        PlanStore,
        DocumentAnnouncer,
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: FileDownload, useValue: { save } },
      ],
    });
    flow = TestBed.inject(DeckExportFlow);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
  });

  function answer(status: number, headers: Record<string, string> = {}): void {
    http
      .expectOne((request) => request.url === URL)
      .flush(status === 200 ? new Blob(['x']) : new Blob([]), { status, statusText: 'x', headers });
  }

  it('is busy and announces the export while the request runs', async () => {
    const done = flow.export('p1', 'v1', 'executive');

    expect(flow.busy()).toBe(true);
    expect(TestBed.inject(DocumentAnnouncer).message()).toBe('Exporting the executive deck.');

    answer(200, { 'Content-Disposition': NAME, 'ReqMapper-Deck-Narrative': 'Agent' });
    await done;

    expect(flow.busy()).toBe(false);
  });

  it('saves the file and shows the downloaded toast for an agent narrative', async () => {
    const done = flow.export('p1', 'v1', 'executive');
    answer(200, { 'Content-Disposition': NAME, 'ReqMapper-Deck-Narrative': 'Agent' });
    await done;

    expect(save).toHaveBeenCalledWith(expect.any(Blob), 'atlas-v1-executive.pptx');
    expect(TestBed.inject(ToastService).toast()?.text).toBe(
      'Deck downloaded: atlas-v1-executive.pptx',
    );
    expect(flow.usedFallback()).toBe(false);
    expect(flow.error()).toBeNull();
  });

  it('saves the file and shows the notice, not a toast, for the fallback narrative', async () => {
    const done = flow.export('p1', 'v1', 'technical');
    answer(200, { 'Content-Disposition': NAME, 'ReqMapper-Deck-Narrative': 'Fallback' });
    await done;

    expect(save).toHaveBeenCalledOnce();
    expect(flow.usedFallback()).toBe(true);
    expect(TestBed.inject(ToastService).toast()).toBeNull();
    expect(TestBed.inject(DocumentAnnouncer).message()).toContain(DECK_FALLBACK_NOTICE);
    expect(TestBed.inject(DocumentAnnouncer).message()).toContain('atlas-v1-executive.pptx');
  });

  it.each([
    [404, 'This plan version no longer exists. Reload the plan and try again.'],
    [400, 'The deck could not be exported. Try again.'],
    [503, 'Deck export is not available on this server.'],
    [500, 'The deck could not be exported. Check your connection and try again.'],
    [0, 'The deck could not be exported. Check your connection and try again.'],
  ])('shows the message for status %i, saves nothing and shows no toast', async (status, text) => {
    const done = flow.export('p1', 'v1', 'executive');
    answer(status);
    await done;

    expect(flow.error()).toBe(text);
    expect(save).not.toHaveBeenCalled();
    expect(TestBed.inject(ToastService).toast()).toBeNull();
    expect(flow.busy()).toBe(false);
  });

  it('clears the previous result on the next export', async () => {
    const first = flow.export('p1', 'v1', 'executive');
    answer(404);
    await first;

    const second = flow.export('p1', 'v1', 'executive');

    expect(flow.error()).toBeNull();
    answer(200, { 'Content-Disposition': NAME });
    await second;
  });

  it('ignores a second export while one is running', async () => {
    const first = flow.export('p1', 'v1', 'executive');
    await flow.export('p1', 'v1', 'technical');

    answer(200, { 'Content-Disposition': NAME });
    await first;

    expect(save).toHaveBeenCalledOnce();
  });

  it('maps menu ids to tones', () => {
    expect(deckToneOf('technical')).toBe('technical');
    expect(deckToneOf('executive')).toBe('executive');
  });
});
