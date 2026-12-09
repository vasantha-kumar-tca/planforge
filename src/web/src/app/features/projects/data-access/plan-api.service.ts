import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { type Observable, map } from 'rxjs';
import { type DeckDownload, type DeckTone } from '../models/deck.model';
import {
  type EstimateChangeRequest,
  type PinChangeRequest,
  type PlanCommentary,
  type PlanFilterQuery,
  type PlanVersion,
} from '../models/plan.model';
import {
  type PlanVersionComparison,
  type PlanVersionList,
  type RestoreVersionRequest,
} from '../models/plan-version.model';
import { type PlanRisks } from '../models/risk.model';
import { deckFrom } from './deck-response';

/**
 * The plan version HTTP calls (plans day5a-tasks-allocator and day5b-matcher-suggestions,
 * section 3.2; filters: plan-hierarchy, section 3.4). No state, no error handling. The two reads and the three writes that make a
 * version take the same optional filter, so every answer is the filtered view of one version.
 * Commentary is whole-plan and never filtered.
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

  /**
   * Answers 201 with the new version, filtered by `filter`. A null `memberId` unpins; a new member
   * on a pinned task repins in this one call. 400 (unknown task, person not in the pool, unpin of
   * an unpinned task, or a filter error); 404 `Plans.VersionNotFound`; 409 `Plans.VersionStale`.
   */
  changePin(
    projectId: string,
    versionId: string,
    change: PinChangeRequest,
    filter: PlanFilterQuery = {},
  ): Observable<PlanVersion> {
    return this.http.post<PlanVersion>(
      `${versionsUrl(projectId)}/${versionId}/pin-changes`,
      change,
      {
        params: filterParams(filter),
      },
    );
  }

  /**
   * Answers 201 with the new version, filtered by `filter`. 404 `Plans.VersionNotFound` or
   * `Plans.SuggestionNotFound`; 409 `Plans.VersionStale`.
   */
  applySuggestion(
    projectId: string,
    versionId: string,
    suggestionId: string,
    filter: PlanFilterQuery = {},
  ): Observable<PlanVersion> {
    return this.http.post<PlanVersion>(
      `${versionsUrl(projectId)}/${versionId}/suggestions/${suggestionId}/apply`,
      null,
      { params: filterParams(filter) },
    );
  }

  /**
   * Answers 200 with the commentary of the version (idempotent, no filter). 404
   * `Plans.VersionNotFound`; 503 with `code` `Plans.CommentaryLlmNotConfigured`,
   * `Plans.CommentaryLlmUnavailable` or `Plans.CommentaryInvalid`.
   */
  requestCommentary(projectId: string, versionId: string): Observable<PlanCommentary> {
    return this.http.post<PlanCommentary>(
      `${versionsUrl(projectId)}/${versionId}/commentary`,
      null,
    );
  }

  /**
   * Answers 200 with the gaps and risks of the version, now with explanations (idempotent, no
   * filter). 404 `Plans.VersionNotFound`; 503 with `code` `Plans.RiskReviewLlmNotConfigured`,
   * `Plans.RiskReviewLlmUnavailable` or `Plans.RiskReviewInvalid`.
   */
  requestRiskReview(projectId: string, versionId: string): Observable<PlanRisks> {
    return this.http.post<PlanRisks>(`${versionsUrl(projectId)}/${versionId}/risk-review`, null);
  }

  /** Answers 200 with every version, newest first (an empty list when there is no plan). 404 `Projects.NotFound`. */
  listVersions(projectId: string): Observable<PlanVersionList> {
    return this.http.get<PlanVersionList>(versionsUrl(projectId));
  }

  /**
   * Answers 200 with what changed from one version to another, all computed by the API. 400
   * `Plans.CompareSameVersion`; 404 when the project or either version is not found.
   */
  compareVersions(
    projectId: string,
    fromVersionId: string,
    toVersionId: string,
  ): Observable<PlanVersionComparison> {
    return this.http.get<PlanVersionComparison>(`${versionsUrl(projectId)}/compare`, {
      params: new HttpParams().set('from', fromVersionId).set('to', toVersionId),
    });
  }

  /**
   * Answers 201 with the new version, a frozen copy of `versionId`, filtered by `filter`. 400
   * `Plans.RestoreCurrentVersion`; 404 `Plans.VersionNotFound`; 409 `Plans.VersionStale` when
   * `request.currentVersionId` is no longer the latest.
   */
  restoreVersion(
    projectId: string,
    versionId: string,
    request: RestoreVersionRequest,
    filter: PlanFilterQuery = {},
  ): Observable<PlanVersion> {
    return this.http.post<PlanVersion>(`${versionsUrl(projectId)}/${versionId}/restore`, request, {
      params: filterParams(filter),
    });
  }

  /**
   * Answers 200 with the PowerPoint deck of one version (a file, not JSON). 400 for a `tone` that
   * is not known; 404 when the project or version is not found; 503 with `code`
   * `Plans.DeckExportNotAvailable` when the deck add-on is not installed.
   */
  downloadDeck(projectId: string, versionId: string, tone: DeckTone): Observable<DeckDownload> {
    return this.http
      .get(`${versionsUrl(projectId)}/${versionId}/deck`, {
        params: new HttpParams().set('tone', tone),
        observe: 'response',
        responseType: 'blob',
      })
      .pipe(map(deckFrom));
  }
}

export function versionsUrl(projectId: string): string {
  return `/api/projects/${projectId}/plan-versions`;
}

/** Only the filters that are set become query parameters: an absent filter means "no filter". */
export function filterParams(filter: PlanFilterQuery): HttpParams {
  let params = new HttpParams();
  for (const [name, value] of Object.entries(filter)) {
    if (typeof value === 'string' && value !== '') {
      params = params.set(name, value);
    }
  }
  return params;
}
