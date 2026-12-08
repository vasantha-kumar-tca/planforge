import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { VERSION_ID } from '../testing/plan-hierarchy.testing';
import { leaveRequest, preview } from '../testing/what-if.testing';
import { WhatIfApiService } from './what-if-api.service';

const PROJECT = 'p-1';
const BASE = `/api/projects/${PROJECT}/plan-versions/${VERSION_ID}/what-if`;

describe('WhatIfApiService', () => {
  let api: WhatIfApiService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    api = TestBed.inject(WhatIfApiService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
  });

  it('posts the message to parse', () => {
    let result;
    api.parse(PROJECT, VERSION_ID, 'Rahul is on leave').subscribe((value) => (result = value));

    const request = http.expectOne(`${BASE}/parse`);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ message: 'Rahul is on leave' });
    request.flush(preview());

    expect(result).toEqual(preview());
  });

  it('posts the changes to check', () => {
    api.check(PROJECT, VERSION_ID, [leaveRequest()]).subscribe();

    const request = http.expectOne(`${BASE}/check`);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ changes: [leaveRequest()] });
    request.flush(preview());
  });

  it('posts the changes to apply, with only the filters that are set', () => {
    api.apply(PROJECT, VERSION_ID, [leaveRequest()], { q: 'api', layer: '' }).subscribe();

    const request = http.expectOne((candidate) => candidate.url === `${BASE}/apply`);
    expect(request.request.method).toBe('POST');
    expect(request.request.params.get('q')).toBe('api');
    expect(request.request.params.has('layer')).toBe(false);
    expect(request.request.body).toEqual({ changes: [leaveRequest()] });
    request.flush({});
  });
});
