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

  async function open(answer: (request: TestRequest) => void): Promise<void> {
    const navigation = router.navigateByUrl(`/projects/${PROJECT_ID}`);
    answer(await vi.waitFor(() => http.expectOne(LATEST_URL)));
    await navigation;
  }

  it.each([
    ['AwaitingBlueprintReview', 'blueprint'],
    ['PlanReady', 'plan'],
    ['Running', 'documents'],
  ] as const satisfies readonly (readonly [PlanningRunStatus, string])[])(
    'opens a %s project on the %s tab',
    async (status, tab) => {
      await open((request) => {
        request.flush(planningRun({ status }));
      });

      expect(router.url).toBe(`/projects/${PROJECT_ID}/${tab}`);
    },
  );

  it.each([404, 500])('opens the documents when the latest run answers %s', async (code) => {
    await open((request) => {
      request.flush(null, { status: code, statusText: 'Error' });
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

    expect((await redirect).navigationBehaviorOptions?.replaceUrl).toBe(true);
  });
});
