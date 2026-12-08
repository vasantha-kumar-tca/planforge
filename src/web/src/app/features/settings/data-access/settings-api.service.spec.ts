import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { SettingsApiService } from './settings-api.service';

describe('SettingsApiService', () => {
  let api: SettingsApiService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    api = TestBed.inject(SettingsApiService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
  });

  it('reads the endpoints with GET /api/integrations/llm-endpoints', () => {
    api.getLlmEndpoints().subscribe();

    const request = http.expectOne('/api/integrations/llm-endpoints');
    expect(request.request.method).toBe('GET');
    request.flush({ probe: 'Completed', endpoints: [] });
  });

  it('reads the tools with GET /api/integrations/external-tools', () => {
    api.getExternalTools().subscribe();

    const request = http.expectOne('/api/integrations/external-tools');
    expect(request.request.method).toBe('GET');
    request.flush({ probe: 'NotConfigured', servers: [] });
  });
});
