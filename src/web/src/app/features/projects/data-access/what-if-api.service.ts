import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { type Observable } from 'rxjs';
import { type PlanFilterQuery, type PlanVersion } from '../models/plan.model';
import {
  type WhatIfChangeRequest,
  type WhatIfChangesRequest,
  type WhatIfMessageRequest,
  type WhatIfPreview,
} from '../models/what-if.model';
import { filterParams, versionsUrl } from './plan-api.service';

/**
 * The What-If HTTP calls (plan day7b-what-if-chat, section 3.3). No state, no error handling.
 * Parse reads a sentence with the AI model; check and apply never call it.
 */
@Injectable({ providedIn: 'root' })
export class WhatIfApiService {
  private readonly http = inject(HttpClient);

  /**
   * Answers 200 with a preview; nothing is saved. 400 validation (`errors.message`); 404; 409
   * `WhatIf.VersionNotCurrent`; 503 with `code` `WhatIf.LlmNotConfigured`, `WhatIf.LlmUnavailable`
   * or `WhatIf.InvalidModelResponse`.
   */
  parse(projectId: string, versionId: string, message: string): Observable<WhatIfPreview> {
    const body: WhatIfMessageRequest = { message };
    return this.http.post<WhatIfPreview>(`${whatIfUrl(projectId, versionId)}/parse`, body);
  }

  /** Answers 200 with a preview of these changes, after a choice. No AI model. 400; 404; 409 `WhatIf.VersionNotCurrent`. */
  check(
    projectId: string,
    versionId: string,
    changes: readonly WhatIfChangeRequest[],
  ): Observable<WhatIfPreview> {
    const body: WhatIfChangesRequest = { changes };
    return this.http.post<WhatIfPreview>(`${whatIfUrl(projectId, versionId)}/check`, body);
  }

  /**
   * Answers 201 with the new version, filtered by `filter`. 400 validation or `WhatIf.ChangesRejected`;
   * 404; 409 `WhatIf.PreviewStale` or `Plans.VersionStale`.
   */
  apply(
    projectId: string,
    versionId: string,
    changes: readonly WhatIfChangeRequest[],
    filter: PlanFilterQuery = {},
  ): Observable<PlanVersion> {
    const body: WhatIfChangesRequest = { changes };
    return this.http.post<PlanVersion>(`${whatIfUrl(projectId, versionId)}/apply`, body, {
      params: filterParams(filter),
    });
  }
}

function whatIfUrl(projectId: string, versionId: string): string {
  return `${versionsUrl(projectId)}/${versionId}/what-if`;
}
