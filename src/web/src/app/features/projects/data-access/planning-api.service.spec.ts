import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import {
  type BlueprintDecisionRequest,
  type BlueprintDiscussionRequest,
  type BlueprintDiscussionResponse,
  type PlanningRun,
  type SwapSuggestionsRequest,
  type SwapSuggestionsResponse,
} from '../models/planning.model';
import { planningRun } from '../testing/planning.testing';
import { PlanningApiService } from './planning-api.service';

const BASE = '/api/projects/p1/planning-runs';

describe('PlanningApiService', () => {
  let api: PlanningApiService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    api = TestBed.inject(PlanningApiService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
  });

  it('gets the latest run', () => {
    const received: PlanningRun[] = [];
    api.getLatest('p1').subscribe((run) => received.push(run));

    const request = http.expectOne(`${BASE}/latest`);
    request.flush(planningRun());

    expect(request.request.method).toBe('GET');
    expect(received).toEqual([planningRun()]);
  });

  it('gets one run', () => {
    api.getRun('p1', 'r1').subscribe();

    expect(http.expectOne(`${BASE}/r1`).request.method).toBe('GET');
  });

  it('starts a run with a POST carrying the scope', () => {
    api.startRun('p1', { mode: 'Teams', teamIds: ['t-1'] }).subscribe();

    const request = http.expectOne(BASE);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ mode: 'Teams', teamIds: ['t-1'] });
  });

  it('lists the teams for the scope dialog', () => {
    api.listTeams().subscribe();

    const request = http.expectOne('/api/resource-pool/teams');
    expect(request.request.method).toBe('GET');
  });

  it('gets the blueprint', () => {
    api.getBlueprint('p1', 'r1').subscribe();

    expect(http.expectOne(`${BASE}/r1/blueprint`).request.method).toBe('GET');
  });

  it('posts the decision as given', () => {
    const decision: BlueprintDecisionRequest = {
      swaps: [
        { layer: 'Hosting', technology: 'AWS', skillName: 'AWS', mandatedSwapConfirmed: true },
      ],
    };
    api.decideBlueprint('p1', 'r1', decision).subscribe();

    const request = http.expectOne(`${BASE}/r1/blueprint-decision`);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual(decision);
  });

  it('retries a run with a POST and no body', () => {
    api.retry('p1', 'r1').subscribe();

    const request = http.expectOne(`${BASE}/r1/retry`);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toBeNull();
  });

  it('posts the swap chat to the blueprint swap-suggestions route', () => {
    const body: SwapSuggestionsRequest = { layer: 'Backend', message: 'lighter', earlierTurns: [] };
    const received: SwapSuggestionsResponse[] = [];
    api.suggestSwaps('p1', 'r1', body).subscribe((response) => received.push(response));

    const request = http.expectOne(`${BASE}/r1/blueprint/swap-suggestions`);
    const response: SwapSuggestionsResponse = {
      suggestions: [],
      remainingTurns: 5,
      maxMessageCharacters: 500,
    };
    request.flush(response);

    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual(body);
    expect(received).toEqual([response]);
  });

  it('posts the discussion to the blueprint discussion route', () => {
    const body: BlueprintDiscussionRequest = {
      message: 'Why?',
      pendingSwaps: [],
      earlierTurns: [],
    };
    const received: BlueprintDiscussionResponse[] = [];
    api.discussBlueprint('p1', 'r1', body).subscribe((response) => received.push(response));

    const request = http.expectOne(`${BASE}/r1/blueprint/discussion`);
    const response: BlueprintDiscussionResponse = {
      answer: 'Because.',
      proposedChanges: [],
      mandatedLayersLeftOut: [],
      remainingTurns: 7,
      maxMessageCharacters: 500,
    };
    request.flush(response);

    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual(body);
    expect(received).toEqual([response]);
  });
});
