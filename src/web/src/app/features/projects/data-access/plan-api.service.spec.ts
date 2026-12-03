import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { type PlanVersion } from '../models/plan.model';
import { planVersion } from '../testing/planning.testing';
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
});
