import { HttpErrorResponse } from '@angular/common/http';
import { inject } from '@angular/core';
import { type CanActivateFn, RedirectCommand, Router } from '@angular/router';
import { type Observable, catchError, forkJoin, map, of, throwError } from 'rxjs';
import { PlanApiService } from './data-access/plan-api.service';
import { PlanningApiService } from './data-access/planning-api.service';
import { type PlanningRun } from './models/planning.model';
import { currentStepOf, projectStepsOf } from './project-steps';
import { type ProjectTab } from './project-tab';

/** What the guards need to know about a project: its latest run and whether a plan version exists. */
export interface ProjectProgress {
  readonly run: PlanningRun | null;
  readonly hasPlan: boolean;
}

function orNothing<T>(source: Observable<T>, nothing: T): Observable<T> {
  return source.pipe(
    catchError((error: unknown) =>
      error instanceof HttpErrorResponse && error.status === 404
        ? of(nothing)
        : throwError(() => error),
    ),
  );
}

/**
 * Reads the latest run and the plan versions. A 404 means "none yet"; no DTO says a plan exists,
 * so a guarded navigation makes these two reads (ADR 0062). Other failures are errors.
 */
export function readProjectProgress(
  runs: PlanningApiService,
  plans: PlanApiService,
  projectId: string,
): Observable<ProjectProgress> {
  return forkJoin({
    run: orNothing<PlanningRun | null>(runs.getLatest(projectId), null),
    versions: orNothing(plans.listVersions(projectId), { versions: [] }),
  }).pipe(map(({ run, versions }) => ({ run, hasPlan: versions.versions.length > 0 })));
}

/** The step a project shows when it is opened or when the one asked for is locked. */
export function currentStepOfProgress(progress: ProjectProgress): ProjectTab {
  return currentStepOf(progress.run, progress.hasPlan);
}

/**
 * Lets Blueprint and Plan open only when their step is not locked. Typing a locked step's address
 * redirects to the current step; `replaceUrl` keeps Back from returning to the locked address. A read
 * that fails lets the step open: the step shows its own error and Try again, instead of the user
 * being sent away without a word.
 */
export const projectStepGuard: CanActivateFn = (route) => {
  const router = inject(Router);
  const projectId = route.parent?.paramMap.get('projectId') ?? route.paramMap.get('projectId');
  const wanted = route.routeConfig?.path;
  if (projectId === null) {
    return new RedirectCommand(router.createUrlTree(['/projects']), { replaceUrl: true });
  }
  const redirectTo = (tab: ProjectTab): RedirectCommand =>
    new RedirectCommand(router.createUrlTree(['/projects', projectId, tab]), { replaceUrl: true });
  return readProjectProgress(inject(PlanningApiService), inject(PlanApiService), projectId).pipe(
    map((progress) => {
      const step = projectStepsOf(progress.run, progress.hasPlan).find(
        (candidate) => candidate.tab === wanted,
      );
      return step?.state === 'locked' ? redirectTo(currentStepOfProgress(progress)) : true;
    }),
    catchError(() => of(true)),
  );
};
