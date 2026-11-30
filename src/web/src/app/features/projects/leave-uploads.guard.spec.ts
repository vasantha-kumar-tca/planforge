import { TestBed } from '@angular/core/testing';
import { type ActivatedRouteSnapshot, type RouterStateSnapshot } from '@angular/router';
import { leaveUploadsGuard } from './leave-uploads.guard';
import { type ProjectDetailPageComponent } from './pages/project-detail-page/project-detail-page.component';

describe('leaveUploadsGuard', () => {
  function ask(canLeave: boolean | Promise<boolean>): unknown {
    const page: Pick<ProjectDetailPageComponent, 'canLeave'> = { canLeave: () => canLeave };
    const route = {} as ActivatedRouteSnapshot;
    const state = {} as RouterStateSnapshot;
    return TestBed.runInInjectionContext(() =>
      leaveUploadsGuard(page as ProjectDetailPageComponent, route, state, state),
    );
  }

  it('lets the person leave when the page says so', () => {
    expect(ask(true)).toBe(true);
  });

  it('waits for the answer the page collects from the person', async () => {
    expect(await ask(Promise.resolve(false))).toBe(false);
  });
});
