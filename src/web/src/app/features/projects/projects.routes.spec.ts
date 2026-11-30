import { leaveUploadsGuard } from './leave-uploads.guard';
import { PROJECTS_ROUTES } from './projects.routes';

describe('PROJECTS_ROUTES', () => {
  const children = PROJECTS_ROUTES.at(0)?.children ?? [];

  it('shows the project list at the feature root', () => {
    expect(children.find((route) => route.path === '')?.title).toBe('Projects · ReqMapper');
  });

  it('shows a project at :projectId and asks before leaving it', () => {
    const detail = children.find((route) => route.path === ':projectId');

    expect(detail?.title).toBe('Project · ReqMapper');
    expect(detail?.canDeactivate).toEqual([leaveUploadsGuard]);
  });

  it('provides the stores both screens share on the parent route', () => {
    expect(PROJECTS_ROUTES.at(0)?.providers).toHaveLength(3);
  });
});
