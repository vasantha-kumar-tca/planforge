import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { type Observable } from 'rxjs';
import { type ExternalToolsStatusResponse } from '../models/external-tools.model';
import { type LlmEndpointStatusResponse } from '../models/llm-endpoints.model';

const INTEGRATIONS_URL = '/api/integrations';

/** The Settings HTTP calls. No state and no error handling: the store does that. */
@Injectable({ providedIn: 'root' })
export class SettingsApiService {
  private readonly http = inject(HttpClient);

  getLlmEndpoints(): Observable<LlmEndpointStatusResponse> {
    return this.http.get<LlmEndpointStatusResponse>(`${INTEGRATIONS_URL}/llm-endpoints`);
  }

  getExternalTools(): Observable<ExternalToolsStatusResponse> {
    return this.http.get<ExternalToolsStatusResponse>(`${INTEGRATIONS_URL}/external-tools`);
  }
}
