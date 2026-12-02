import { inject } from '@angular/core';
import { type CanActivateFn, RedirectCommand, Router } from '@angular/router';
import { catchError, map, of } from 'rxjs';
import { PlanningApiService } from './data-access/planning-api.service';
import { type PlanningRunStatus } from './models/planning.model';
import { defaultTabFor } from './project-tab';

/**
 * `/projects/:projectId` has no page of its own: it redirects to the tab that matters now. The
 * frame (and its stores) does not exist yet at this point, so the guard asks the API itself.
 * No run (404) and a failed read both open Documents. `replaceUrl` keeps Back from returning to
 * the bare project address. A route without a project id cannot name a tab, so it goes to the
 * list of projects.
 */
export const projectDefaultTabGuard: CanActivateFn = (route) => {
  const router = inject(Router);
  const projectId = route.paramMap.get('projectId');
  if (projectId === null) {
    return new RedirectCommand(router.createUrlTree(['/projects']), { replaceUrl: true });
  }
  const redirectTo = (status: PlanningRunStatus | null): RedirectCommand =>
    new RedirectCommand(router.createUrlTree(['/projects', projectId, defaultTabFor(status)]), {
      replaceUrl: true,
    });
  return inject(PlanningApiService)
    .getLatest(projectId)
    .pipe(
      map((run) => redirectTo(run.status)),
      catchError(() => of(redirectTo(null))),
    );
};
