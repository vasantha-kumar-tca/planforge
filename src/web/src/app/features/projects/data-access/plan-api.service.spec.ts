import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { type PlanVersion } from '../models/plan.model';
import { planVersion, readyCommentary } from '../testing/planning.testing';
import { versionList } from '../testing/plan-version.testing';
import { readyRisks } from '../testing/risk.testing';
import { PlanApiService } from './plan-api.service';

const BASE = '/api/projects/p1/plan-versions';

describe('PlanApiService', () => {
  let api: PlanApiService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    api = TestBed.inject(PlanApiService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
  });

  it('gets the latest plan version', () => {
    const received: PlanVersion[] = [];
    api.getLatest('p1').subscribe((version) => received.push(version));

    const request = http.expectOne(`${BASE}/latest`);
    request.flush(planVersion());

    expect(request.request.method).toBe('GET');
    expect(received).toEqual([planVersion()]);
  });

  it('gets one plan version by id', () => {
    api.get('p1', 'v1').subscribe();

    expect(http.expectOne(`${BASE}/v1`).request.method).toBe('GET');
  });

  it('sends only the filters that are set, on the latest read', () => {
    api.getLatest('p1', { q: 'api', status: 'SkillGap', layer: '' }).subscribe();

    const request = http.expectOne((candidate) => candidate.url === `${BASE}/latest`);
    expect(request.request.params.keys().sort()).toEqual(['q', 'status']);
    expect(request.request.params.get('q')).toBe('api');
    expect(request.request.params.get('status')).toBe('SkillGap');
  });

  it('sends the filters on the read of one version', () => {
    api.get('p1', 'v1', { assignee: 'm1', layer: 'Backend' }).subscribe();

    expect(http.expectOne(`${BASE}/v1?assignee=m1&layer=Backend`).request.method).toBe('GET');
  });

  it('sends the filters on the estimate change, not in the body', () => {
    api.changeEstimate('p1', 'v1', { taskId: 'T2', estimatedHours: 24 }, { q: 'api' }).subscribe();

    const request = http.expectOne(`${BASE}/v1/estimate-changes?q=api`);
    expect(request.request.body).toEqual({ taskId: 'T2', estimatedHours: 24 });
  });

  it('posts the estimate change to the version it is based on', () => {
    api.changeEstimate('p1', 'v1', { taskId: 'T2', estimatedHours: 24 }).subscribe();

    const request = http.expectOne(`${BASE}/v1/estimate-changes`);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ taskId: 'T2', estimatedHours: 24 });
  });

  it('posts a pin change with the filters in the query, not in the body', () => {
    api
      .changePin('p1', 'v1', { taskId: 'T2', memberId: 'm1' }, { assignee: 'm1', q: 'api' })
      .subscribe();

    const request = http.expectOne((candidate) => candidate.url === `${BASE}/v1/pin-changes`);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ taskId: 'T2', memberId: 'm1' });
    expect(request.request.params.get('assignee')).toBe('m1');
    expect(request.request.params.get('q')).toBe('api');
  });

  it('unpins with a null member', () => {
    api.changePin('p1', 'v1', { taskId: 'T2', memberId: null }).subscribe();

    expect(http.expectOne(`${BASE}/v1/pin-changes`).request.body).toEqual({
      taskId: 'T2',
      memberId: null,
    });
  });

  it('applies a suggestion with no body and the filters in the query', () => {
    api.applySuggestion('p1', 'v1', 'SG2', { layer: 'Backend' }).subscribe();

    const request = http.expectOne(`${BASE}/v1/suggestions/SG2/apply?layer=Backend`);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toBeNull();
  });

  it('requests the commentary without any filter', () => {
    const received: string[] = [];
    api
      .requestCommentary('p1', 'v1')
      .subscribe((commentary) => received.push(commentary.versionId));

    const request = http.expectOne(`${BASE}/v1/commentary`);
    request.flush(readyCommentary({ versionId: 'v1' }));

    expect(request.request.method).toBe('POST');
    expect(request.request.body).toBeNull();
    expect(received).toEqual(['v1']);
  });

  it('requests the risk review of a version with no body', () => {
    const received: string[] = [];
    api.requestRiskReview('p1', 'v1').subscribe((risks) => received.push(risks.versionId));

    const request = http.expectOne(`${BASE}/v1/risk-review`);
    request.flush(readyRisks('v1'));

    expect(request.request.method).toBe('POST');
    expect(request.request.body).toBeNull();
    expect(received).toEqual(['v1']);
  });

  it('lists the versions of the project', () => {
    const received: number[] = [];
    api.listVersions('p1').subscribe((list) => received.push(list.versions.length));

    const request = http.expectOne(BASE);
    request.flush(versionList());

    expect(request.request.method).toBe('GET');
    expect(received).toEqual([3]);
  });

  it('compares two versions with from and to as query parameters', () => {
    api.compareVersions('p1', 'a', 'b').subscribe();

    const request = http.expectOne((candidate) => candidate.url === `${BASE}/compare`);
    expect(request.request.method).toBe('GET');
    expect(request.request.params.get('from')).toBe('a');
    expect(request.request.params.get('to')).toBe('b');
  });

  it('restores a version, naming the version the user believes is current, with the filters', () => {
    api.restoreVersion('p1', 'v1', { currentVersionId: 'v3' }, { q: 'api' }).subscribe();

    const request = http.expectOne(`${BASE}/v1/restore?q=api`);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ currentVersionId: 'v3' });
  });

  it('downloads a deck as a blob with the tone, and reads the file name and narrative', () => {
    const received: { fileName: string; narrative: string }[] = [];
    api.downloadDeck('p1', 'v1', 'technical').subscribe((deck) => received.push(deck));

    const request = http.expectOne((candidate) => candidate.url === `${BASE}/v1/deck`);
    request.flush(new Blob(['pptx']), {
      headers: {
        'Content-Disposition': 'attachment; filename="atlas-v1-technical.pptx"',
        'PlanForge-Deck-Narrative': 'Fallback',
      },
    });

    expect(request.request.method).toBe('GET');
    expect(request.request.responseType).toBe('blob');
    expect(request.request.params.get('tone')).toBe('technical');
    expect(received).toEqual([
      expect.objectContaining({ fileName: 'atlas-v1-technical.pptx', narrative: 'Fallback' }),
    ]);
  });
});
