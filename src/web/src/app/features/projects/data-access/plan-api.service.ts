import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { type Observable } from 'rxjs';
import {
  type EstimateChangeRequest,
  type PlanFilterQuery,
  type PlanVersion,
} from '../models/plan.model';

/**
 * The plan version HTTP calls (plan day5a-tasks-allocator, section 3.2; filters: plan-hierarchy,
 * section 3.4). No state, no error handling. The two reads and the estimate edit take the same
 * optional filter, so every answer is the filtered view of one version.
 */
@Injectable({ providedIn: 'root' })
export class PlanApiService {
  private readonly http = inject(HttpClient);

  /** 404 `Plans.NoPlanYet` when the project has no plan version. 400 when a filter value is invalid. */
  getLatest(projectId: string, filter: PlanFilterQuery = {}): Observable<PlanVersion> {
    return this.http.get<PlanVersion>(`${versionsUrl(projectId)}/latest`, {
      params: filterParams(filter),
    });
  }

  /** 404 `Plans.VersionNotFound`. 400 when a filter value is invalid. */
  get(projectId: string, versionId: string, filter: PlanFilterQuery = {}): Observable<PlanVersion> {
    return this.http.get<PlanVersion>(`${versionsUrl(projectId)}/${versionId}`, {
      params: filterParams(filter),
    });
  }

  /**
   * Answers 201 with the new version (Location `/{newVersionId}`), filtered by `filter`. 400
   * `Plans.UnknownTask`, or a validation 400 with `errors.estimatedHours` and no code; 404
   * `Plans.VersionNotFound`; 409 `Plans.VersionStale` when `versionId` is no longer the latest.
   */
  changeEstimate(
    projectId: string,
    versionId: string,
    change: EstimateChangeRequest,
    filter: PlanFilterQuery = {},
  ): Observable<PlanVersion> {
    return this.http.post<PlanVersion>(
      `${versionsUrl(projectId)}/${versionId}/estimate-changes`,
      change,
      { params: filterParams(filter) },
    );
  }
}

function versionsUrl(projectId: string): string {
  return `/api/projects/${projectId}/plan-versions`;
}

/** Only the filters that are set become query parameters: an absent filter means "no filter". */
function filterParams(filter: PlanFilterQuery): HttpParams {
  let params = new HttpParams();
  for (const [name, value] of Object.entries(filter)) {
    if (typeof value === 'string' && value !== '') {
      params = params.set(name, value);
    }
  }
  return params;
}
