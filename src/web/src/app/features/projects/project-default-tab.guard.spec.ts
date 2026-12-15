import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  type TestRequest,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import {
  type ActivatedRouteSnapshot,
  type RedirectCommand,
  type RouterStateSnapshot,
  Router,
  convertToParamMap,
  provideRouter,
} from '@angular/router';
import { type Observable, firstValueFrom } from 'rxjs';
import { projectDefaultTabGuard } from './project-default-tab.guard';
import { type PlanningRunStatus } from './models/planning.model';
import { planningRun } from './testing/planning.testing';
import { PROJECT_ID } from './testing/projects.testing';

const LATEST_URL = `/api/projects/${PROJECT_ID}/planning-runs/latest`;
const VERSIONS_URL = `/api/projects/${PROJECT_ID}/plan-versions`;

describe('projectDefaultTabGuard', () => {
  let http: HttpTestingController;
  let router: Router;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([
          {
            path: 'projects/:projectId',
            children: [
              { path: '', pathMatch: 'full', canActivate: [projectDefaultTabGuard], children: [] },
              { path: 'documents', children: [] },
              { path: 'blueprint', children: [] },
              { path: 'plan', children: [] },
            ],
          },
        ]),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
  });

  afterEach(() => {
    http.verify();
  });

  async function open(
    answerRun: (request: TestRequest) => void,
    versions: readonly object[] = [],
  ): Promise<void> {
    const navigation = router.navigateByUrl(`/projects/${PROJECT_ID}`);
    answerRun(await vi.waitFor(() => http.expectOne(LATEST_URL)));
    const request = http.expectOne(VERSIONS_URL);
    if (!request.cancelled) {
      request.flush({ versions });
    }
    await navigation;
  }

  it.each([
    ['AwaitingBlueprintReview', false, 'blueprint'],
    ['PlanReady', true, 'plan'],
    ['Running', false, 'documents'],
    ['Running', true, 'documents'],
    ['NeedsClarification', false, 'documents'],
  ] as const satisfies readonly (readonly [PlanningRunStatus, boolean, string])[])(
    'opens a %s project (plan exists: %s) on the %s tab',
    async (status, hasPlan, tab) => {
      await open(
        (request) => {
          request.flush(planningRun({ status }));
        },
        hasPlan ? [{ number: 1 }] : [],
      );

      expect(router.url).toBe(`/projects/${PROJECT_ID}/${tab}`);
    },
  );

  it('opens the documents when the project has no run', async () => {
    await open((request) => {
      request.flush(null, { status: 404, statusText: 'Not Found' });
    });

    expect(router.url).toBe(`/projects/${PROJECT_ID}/documents`);
  });

  it('opens the documents when the latest run cannot be read', async () => {
    await open((request) => {
      request.flush(null, { status: 500, statusText: 'Error' });
    });

    expect(router.url).toBe(`/projects/${PROJECT_ID}/documents`);
  });

  it('goes to the list of projects when the route has no project id', () => {
    const route = { paramMap: convertToParamMap({}) } as ActivatedRouteSnapshot;

    const result = TestBed.runInInjectionContext(() =>
      projectDefaultTabGuard(route, {} as RouterStateSnapshot),
    ) as RedirectCommand;

    expect(result.redirectTo.toString()).toBe('/projects');
    expect(result.navigationBehaviorOptions?.replaceUrl).toBe(true);
  });

  it('replaces the bare address in the history, so Back does not return to it', async () => {
    const route = {
      paramMap: convertToParamMap({ projectId: PROJECT_ID }),
    } as ActivatedRouteSnapshot;
    const result = TestBed.runInInjectionContext(() =>
      projectDefaultTabGuard(route, {} as RouterStateSnapshot),
    ) as Observable<RedirectCommand>;
    const redirect = firstValueFrom(result);
    http.expectOne(LATEST_URL).flush(planningRun({ status: 'PlanReady' }));
    http.expectOne(VERSIONS_URL).flush({ versions: [{ number: 1 }] });

    expect((await redirect).navigationBehaviorOptions?.replaceUrl).toBe(true);
  });
});
