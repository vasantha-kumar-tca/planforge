import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router, convertToParamMap, provideRouter } from '@angular/router';
import { type PlanFilterQuery } from '../models/plan.model';
import { filterQueryOf, writeFilterToUrl } from './plan-filter-query';

describe('filterQueryOf', () => {
  function read(params: Record<string, string>): PlanFilterQuery {
    return filterQueryOf(convertToParamMap(params));
  }

  it('reads every filter from the address', () => {
    expect(read({ q: 'api', assignee: 'm1', layer: 'Backend', status: 'Unassigned' })).toEqual({
      q: 'api',
      assignee: 'm1',
      layer: 'Backend',
      status: 'Unassigned',
    });
  });

  it('is empty without filters', () => {
    expect(read({})).toEqual({});
  });

  it('ignores empty values', () => {
    expect(read({ q: '', assignee: '', layer: '', status: '' })).toEqual({});
  });

  it.each([
    ['unassigned', 'Unassigned'],
    ['UNASSIGNED', 'Unassigned'],
    ['skillGap', 'SkillGap'],
    ['skillgap', 'SkillGap'],
    ['assigned', 'Assigned'],
  ])('reads the status %s in any letter case as %s, as the API does', (value, status) => {
    expect(read({ status })).toEqual({ status });
    expect(read({ status: value })).toEqual({ status });
  });

  it('ignores a status that is not known', () => {
    expect(read({ status: 'done', q: 'api' })).toEqual({ q: 'api' });
  });
});

describe('writeFilterToUrl', () => {
  it('writes the filters and removes the ones that are not set, without a history entry', () => {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    const router = TestBed.inject(Router);
    const route = TestBed.inject(ActivatedRoute);
    const navigate = vi.spyOn(router, 'navigate').mockResolvedValue(true);

    writeFilterToUrl(router, route, { q: 'api', status: 'SkillGap' });

    expect(navigate).toHaveBeenCalledWith([], {
      relativeTo: route,
      queryParams: { q: 'api', assignee: undefined, layer: undefined, status: 'SkillGap' },
      queryParamsHandling: 'merge',
      replaceUrl: true,
    });
  });
});
