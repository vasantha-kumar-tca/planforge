import { type ActivatedRoute, type ParamMap, type Router } from '@angular/router';
import { type PlanFilterQuery, type PlanTaskStatus } from '../models/plan.model';

const FILTER_STATUSES: readonly PlanTaskStatus[] = ['Assigned', 'Unassigned', 'SkillGap'];

/** The filters in the address of the Plan tab; a status is read in any letter case, as the API does, and a value that is not a known filter is ignored. */
export function filterQueryOf(params: ParamMap): PlanFilterQuery {
  const q = params.get('q');
  const assignee = params.get('assignee');
  const layer = params.get('layer');
  const wanted = params.get('status')?.toLowerCase();
  const status = FILTER_STATUSES.find((candidate) => candidate.toLowerCase() === wanted);
  return {
    ...(q === null || q === '' ? {} : { q }),
    ...(assignee === null || assignee === '' ? {} : { assignee }),
    ...(layer === null || layer === '' ? {} : { layer }),
    ...(status === undefined ? {} : { status }),
  };
}

/** The filters live in the address, so a reload or a shared link shows the same rows. */
export function writeFilterToUrl(
  router: Router,
  route: ActivatedRoute,
  filter: PlanFilterQuery,
): void {
  const { q, assignee, layer, status } = filter;
  void router.navigate([], {
    relativeTo: route,
    queryParams: { q, assignee, layer, status },
    queryParamsHandling: 'merge',
    replaceUrl: true,
  });
}
