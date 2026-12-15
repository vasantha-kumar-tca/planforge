import { inject } from '@angular/core';
import { type CanActivateFn, RedirectCommand, Router } from '@angular/router';
import { catchError, map, of } from 'rxjs';
import { PlanApiService } from './data-access/plan-api.service';
import { PlanningApiService } from './data-access/planning-api.service';
import { currentStepOfProgress, readProjectProgress } from './project-step.guard';
import { type ProjectTab } from './project-tab';

/**
 * `/projects/:projectId` has no page of its own: it redirects to the current step. The frame (and
 * its stores) does not exist yet at this point, so the guard asks the API itself. No run and a
 * failed read both open Requirements. `replaceUrl` keeps Back from returning to the bare project
 * address. A route without a project id cannot name a step, so it goes to the list of projects.
 */
export const projectDefaultTabGuard: CanActivateFn = (route) => {
  const router = inject(Router);
  const projectId = route.paramMap.get('projectId');
  if (projectId === null) {
    return new RedirectCommand(router.createUrlTree(['/projects']), { replaceUrl: true });
  }
  const redirectTo = (tab: ProjectTab): RedirectCommand =>
    new RedirectCommand(router.createUrlTree(['/projects', projectId, tab]), { replaceUrl: true });
  return readProjectProgress(inject(PlanningApiService), inject(PlanApiService), projectId).pipe(
    map((progress) => redirectTo(currentStepOfProgress(progress))),
    catchError(() => of(redirectTo('documents'))),
  );
};
