import { type Route } from '@angular/router';
import { leaveUploadsGuard } from './leave-uploads.guard';
import { projectStepGuard } from './project-step.guard';
import { PROJECTS_ROUTES } from './projects.routes';

describe('PROJECTS_ROUTES', () => {
  const children = PROJECTS_ROUTES.at(0)?.children ?? [];
  const frame = children.find((route) => route.path === ':projectId');
  const tabs = frame?.children ?? [];

  function tab(path: string): Route | undefined {
    return tabs.find((route) => route.path === path);
  }

  it('shows the project list at the feature root', () => {
    expect(children.find((route) => route.path === '')?.title).toBe('Projects · ReqMapper');
  });

  it('shows a project in a frame that asks before leaving it', () => {
    expect(frame?.canDeactivate).toEqual([leaveUploadsGuard]);
  });

  it('leaves the title to the frame, which knows the tab and the project name', () => {
    expect(frame?.title).toBeUndefined();
  });

  it('has one child route for each tab', () => {
    expect(tabs.map((route) => route.path)).toEqual(['', 'documents', 'blueprint', 'plan']);
  });

  it('redirects the bare project address to a tab', () => {
    expect(tab('')?.canActivate).toHaveLength(1);
    expect(tab('')?.pathMatch).toBe('full');
  });

  it.each(['blueprint', 'plan'])('guards the %s step so a locked address redirects', (path) => {
    expect(tab(path)?.canActivate).toEqual([projectStepGuard]);
  });

  it('never guards Requirements, which always opens', () => {
    expect(tab('documents')?.canActivate).toBeUndefined();
  });

  it('provides the stores both screens share on the parent route', () => {
    expect(PROJECTS_ROUTES.at(0)?.providers).toHaveLength(3);
  });
});
