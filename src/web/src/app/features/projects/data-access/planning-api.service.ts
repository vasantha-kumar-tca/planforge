import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { type Observable } from 'rxjs';
import {
  type BlueprintDecisionRequest,
  type PlanningRun,
  type PlanningRunAccepted,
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

  startRun(projectId: string): Observable<PlanningRunAccepted> {
    return this.http.post<PlanningRunAccepted>(runsUrl(projectId), null);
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
}

function runsUrl(projectId: string): string {
  return `/api/projects/${projectId}/planning-runs`;
}
