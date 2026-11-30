import { Location } from '@angular/common';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { of } from 'rxjs';
import { routes } from '../../app.routes';
import { ResourcePoolApiService } from './data-access/resource-pool-api.service';
import { SkillAliasStore } from './data-access/skill-alias.store';
import { RESOURCE_POOL_ROUTES, SKILLS_ROUTES } from './resource-pool.routes';
import { OLD_SKILLS_SECTION_FRAGMENT } from './skills-fragment.guard';

describe('resource pool and skills routes', () => {
  it('titles the Skills route and gives it the alias store', () => {
    const route = SKILLS_ROUTES.at(0);

    expect(route?.title).toBe('Skills · ReqMapper');
    expect(route?.providers).toContain(SkillAliasStore);
  });

  it('does not give the Resource pool route the alias store', () => {
    expect(RESOURCE_POOL_ROUTES.at(0)?.providers).not.toContain(SkillAliasStore);
  });

  describe('navigating', () => {
    let harness: RouterTestingHarness;
    let location: Location;

    beforeEach(async () => {
      const api = {
        listMembers: () => of([]),
        getRules: () => of(undefined),
        getPoolSkills: () => of({ skills: [] }),
        listAliasGroups: () => of([]),
      };
      TestBed.configureTestingModule({
        providers: [provideRouter(routes), { provide: ResourcePoolApiService, useValue: api }],
      });
      harness = await RouterTestingHarness.create();
      location = TestBed.inject(Location);
    });

    it('opens the Skills page at /skills', async () => {
      await harness.navigateByUrl('/skills');

      expect(location.path()).toBe('/skills');
      expect(harness.routeNativeElement?.querySelector('h1')?.textContent.trim()).toBe('Skills');
    });

    it('still opens the Resource pool at /resource-pool, with no skills panel', async () => {
      await harness.navigateByUrl('/resource-pool');

      expect(location.path()).toBe('/resource-pool');
      expect(harness.routeNativeElement?.querySelector('h1')?.textContent.trim()).toBe(
        'Resource pool',
      );
      expect(harness.routeNativeElement?.querySelector('rm-skills-panel')).toBeNull();
    });

    it('sends the old skills section link to /skills', async () => {
      await harness.navigateByUrl(`/resource-pool#${OLD_SKILLS_SECTION_FRAGMENT}`);

      expect(location.path()).toBe('/skills');
      expect(harness.routeNativeElement?.querySelector('h1')?.textContent.trim()).toBe('Skills');
    });

    it('replaces the history entry on that redirect, so Back does not bounce', async () => {
      const replaceState = vi.spyOn(location, 'replaceState');
      const go = vi.spyOn(location, 'go');

      await harness.navigateByUrl(`/resource-pool#${OLD_SKILLS_SECTION_FRAGMENT}`);

      expect(replaceState).toHaveBeenCalledWith('/skills', '', expect.anything());
      expect(go).not.toHaveBeenCalled();
    });

    it('ignores any other fragment', async () => {
      await harness.navigateByUrl('/resource-pool#something-else');

      expect(location.path(true)).toBe('/resource-pool#something-else');
    });
  });
});
