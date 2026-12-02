import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { type Observable } from 'rxjs';
import { type EstimateChangeRequest, type PlanVersion } from '../models/plan.model';

/** The plan version HTTP calls (plan day5a-tasks-allocator, section 3.2). No state, no error handling. */
@Injectable({ providedIn: 'root' })
export class PlanApiService {
  private readonly http = inject(HttpClient);

  /** 404 `Plans.NoPlanYet` when the project has no plan version. */
  getLatest(projectId: string): Observable<PlanVersion> {
    return this.http.get<PlanVersion>(`${versionsUrl(projectId)}/latest`);
  }

  /** 404 `Plans.VersionNotFound`. */
  get(projectId: string, versionId: string): Observable<PlanVersion> {
    return this.http.get<PlanVersion>(`${versionsUrl(projectId)}/${versionId}`);
  }

  /**
   * Answers 201 with the new version (Location `/{newVersionId}`). 400 `Plans.UnknownTask`, or a
   * validation 400 with `errors.estimatedHours` and no code; 404 `Plans.VersionNotFound`; 409
   * `Plans.VersionStale` when `versionId` is no longer the latest.
   */
  changeEstimate(
    projectId: string,
    versionId: string,
    change: EstimateChangeRequest,
  ): Observable<PlanVersion> {
    return this.http.post<PlanVersion>(
      `${versionsUrl(projectId)}/${versionId}/estimate-changes`,
      change,
    );
  }
}

function versionsUrl(projectId: string): string {
  return `/api/projects/${projectId}/plan-versions`;
}
