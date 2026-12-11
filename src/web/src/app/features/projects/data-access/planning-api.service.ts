import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { type Observable } from 'rxjs';
import {
  type BlueprintDecisionRequest,
  type BlueprintDiscussionRequest,
  type BlueprintDiscussionResponse,
  type PlanningRun,
  type PlanningRunAccepted,
  type StartPlanningRunRequest,
  type SwapSuggestionsRequest,
  type SwapSuggestionsResponse,
  type TeamOption,
  type TechBlueprint,
} from '../models/planning.model';

/** The planning HTTP calls (plan day4-architect-checkpoint, section 3.2). No state, no error handling. */
@Injectable({ providedIn: 'root' })
export class PlanningApiService {
  private readonly http = inject(HttpClient);

  /** 404 `Planning.NoRunYet` when the project has never been planned. */
  getLatest(projectId: string): Observable<PlanningRun> {
    return this.http.get<PlanningRun>(`${runsUrl(projectId)}/latest`);
  }

  getRun(projectId: string, runId: string): Observable<PlanningRun> {
    return this.http.get<PlanningRun>(`${runsUrl(projectId)}/${runId}`);
  }

  startRun(projectId: string, request: StartPlanningRunRequest): Observable<PlanningRunAccepted> {
    return this.http.post<PlanningRunAccepted>(runsUrl(projectId), request);
  }

  /** The teams the scope dialog offers. */
  listTeams(): Observable<TeamOption[]> {
    return this.http.get<TeamOption[]>('/api/resource-pool/teams');
  }

  getBlueprint(projectId: string, runId: string): Observable<TechBlueprint> {
    return this.http.get<TechBlueprint>(`${runsUrl(projectId)}/${runId}/blueprint`);
  }

  decideBlueprint(
    projectId: string,
    runId: string,
    decision: BlueprintDecisionRequest,
  ): Observable<PlanningRunAccepted> {
    return this.http.post<PlanningRunAccepted>(
      `${runsUrl(projectId)}/${runId}/blueprint-decision`,
      decision,
    );
  }

  retry(projectId: string, runId: string): Observable<PlanningRunAccepted> {
    return this.http.post<PlanningRunAccepted>(`${runsUrl(projectId)}/${runId}/retry`, null);
  }

  /** 200 with an answer and 0 to 3 checked changes; 503 `BlueprintDiscussion.*` when the model cannot answer. Saves nothing. */
  discussBlueprint(
    projectId: string,
    runId: string,
    request: BlueprintDiscussionRequest,
  ): Observable<BlueprintDiscussionResponse> {
    return this.http.post<BlueprintDiscussionResponse>(
      `${runsUrl(projectId)}/${runId}/blueprint/discussion`,
      request,
    );
  }

  /** 200 with 0 to 3 suggestions; 503 `SwapSuggestions.*` when the model cannot answer. Saves nothing. */
  suggestSwaps(
    projectId: string,
    runId: string,
    request: SwapSuggestionsRequest,
  ): Observable<SwapSuggestionsResponse> {
    return this.http.post<SwapSuggestionsResponse>(
      `${runsUrl(projectId)}/${runId}/blueprint/swap-suggestions`,
      request,
    );
  }
}

function runsUrl(projectId: string): string {
  return `/api/projects/${projectId}/planning-runs`;
}
