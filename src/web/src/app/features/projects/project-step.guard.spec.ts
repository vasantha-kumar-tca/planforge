import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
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
import { projectStepGuard } from './project-step.guard';
import { type PlanningRunStatus, type PlanningStage } from './models/planning.model';
import { planningRun } from './testing/planning.testing';
import { PROJECT_ID } from './testing/projects.testing';

const RUN_URL = `/api/projects/${PROJECT_ID}/planning-runs/latest`;
const VERSIONS_URL = `/api/projects/${PROJECT_ID}/plan-versions`;

describe('projectStepGuard', () => {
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
              { path: 'documents', children: [] },
              { path: 'blueprint', canActivate: [projectStepGuard], children: [] },
              { path: 'plan', canActivate: [projectStepGuard], children: [] },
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

  interface Answers {
    readonly run: { status: PlanningRunStatus; stage: PlanningStage } | number;
    readonly versions: number | number[];
  }

  /** Answers the reads of each guarded navigation in turn: a redirect to a guarded step reads again. */
  async function open(path: string, ...rounds: Answers[]): Promise<void> {
    const navigation = router.navigateByUrl(`/projects/${PROJECT_ID}/${path}`);
    for (const answers of rounds) {
      const run = await vi.waitFor(() => http.expectOne(RUN_URL));
      const versions = http.expectOne(VERSIONS_URL);
      if (typeof answers.run === 'number') {
        run.flush(null, { status: answers.run, statusText: 'Error' });
      } else {
        run.flush(planningRun(answers.run));
      }
      if (versions.cancelled) {
        continue;
      }
      if (typeof answers.versions === 'number') {
        versions.flush(null, { status: answers.versions, statusText: 'Error' });
      } else {
        versions.flush({ versions: answers.versions.map((number) => ({ number })) });
      }
    }
    await navigation;
  }

  const AWAITING = { status: 'AwaitingBlueprintReview', stage: 'DesigningBlueprint' } as const;
  const ANALYSING = { status: 'Running', stage: 'Analysing' } as const;

  it('opens Blueprint when the run has a blueprint', async () => {
    await open('blueprint', { run: AWAITING, versions: 404 });

    expect(router.url).toBe(`/projects/${PROJECT_ID}/blueprint`);
  });

  it('opens Plan when a plan version exists', async () => {
    await open('plan', { run: ANALYSING, versions: [1] });

    expect(router.url).toBe(`/projects/${PROJECT_ID}/plan`);
  });

  it('sends a typed Blueprint address to Requirements when no run has a blueprint', async () => {
    await open('blueprint', { run: 404, versions: 404 });

    expect(router.url).toBe(`/projects/${PROJECT_ID}/documents`);
  });

  it('sends a typed Plan address to the current step', async () => {
    await open(
      'plan',
      { run: AWAITING, versions: [] as number[] },
      { run: AWAITING, versions: [] as number[] },
    );

    expect(router.url).toBe(`/projects/${PROJECT_ID}/blueprint`);
  });

  it.each([
    [500, 404],
    [404, 500],
  ])(
    'lets the step open when a read fails (run %s, versions %s), so it can show its error',
    async (run, versions) => {
      await open('plan', { run, versions });

      expect(router.url).toBe(`/projects/${PROJECT_ID}/plan`);
    },
  );

  it('replaces the locked address in the history, so Back does not return to it', async () => {
    const route = {
      paramMap: convertToParamMap({}),
      parent: { paramMap: convertToParamMap({ projectId: PROJECT_ID }) },
      routeConfig: { path: 'plan' },
    } as unknown as ActivatedRouteSnapshot;
    const result = TestBed.runInInjectionContext(() =>
      projectStepGuard(route, {} as RouterStateSnapshot),
    ) as Observable<RedirectCommand>;
    const redirect = firstValueFrom(result);
    http.expectOne(RUN_URL).flush(null, { status: 404, statusText: 'Not Found' });
    http.expectOne(VERSIONS_URL).flush(null, { status: 404, statusText: 'Not Found' });

    expect((await redirect).navigationBehaviorOptions?.replaceUrl).toBe(true);
  });

  it('goes to the list of projects when the route has no project id', () => {
    const route = {
      paramMap: convertToParamMap({}),
      parent: null,
    } as unknown as ActivatedRouteSnapshot;

    const result = TestBed.runInInjectionContext(() =>
      projectStepGuard(route, {} as RouterStateSnapshot),
    ) as RedirectCommand;

    expect(result.redirectTo.toString()).toBe('/projects');
  });
});
