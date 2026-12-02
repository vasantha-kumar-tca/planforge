import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { DocumentAnnouncer } from '../../data-access/document-announcer.store';
import { EVENT_SOURCE_FACTORY } from '../../data-access/document-events.service';
import { PlanStore } from '../../data-access/plan.store';
import { PlanningRunStore } from '../../data-access/planning-run.store';
import { type PlanningRun } from '../../models/planning.model';
import { FakeEventSources } from '../../testing/fake-event-source.testing';
import { planVersion, planningRun } from '../../testing/planning.testing';
import { PROJECT_ID } from '../../testing/projects.testing';
import { PlanTabPageComponent } from './plan-tab-page.component';

const RUNS_URL = `/api/projects/${PROJECT_ID}/planning-runs`;
const LATEST_RUN_URL = `${RUNS_URL}/latest`;
const LATEST_PLAN_URL = `/api/projects/${PROJECT_ID}/plan-versions/latest`;
const SERVER_ERROR = { status: 500, statusText: 'Error' };

const planReady = planningRun({ status: 'PlanReady', stage: 'AllocatingCapacity' });

describe('PlanTabPageComponent', () => {
  let http: HttpTestingController;
  let planning: PlanningRunStore;
  let plan: PlanStore;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        PlanningRunStore,
        PlanStore,
        DocumentAnnouncer,
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: EVENT_SOURCE_FACTORY, useValue: new FakeEventSources().factory },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    planning = TestBed.inject(PlanningRunStore);
    plan = TestBed.inject(PlanStore);
  });

  afterEach(() => {
    http.verify();
    document.body.replaceChildren();
  });

  async function loadRun(run: PlanningRun | null): Promise<void> {
    const loading = planning.loadLatest(PROJECT_ID);
    const request = http.expectOne(LATEST_RUN_URL);
    if (run === null) {
      request.flush(null, { status: 404, statusText: 'Not Found' });
    } else {
      request.flush(run);
    }
    await loading;
  }

  async function open(): Promise<ComponentFixture<PlanTabPageComponent>> {
    const fixture = TestBed.createComponent(PlanTabPageComponent);
    fixture.componentRef.setInput('projectId', PROJECT_ID);
    document.body.append(fixture.nativeElement as HTMLElement);
    await fixture.whenStable();
    return fixture;
  }

  function root(fixture: ComponentFixture<unknown>): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function button(fixture: ComponentFixture<unknown>, label: string): HTMLButtonElement {
    const found = Array.from(root(fixture).querySelectorAll('button')).find(
      (candidate) => candidate.textContent.trim() === label,
    );
    if (found === undefined) {
      throw new Error(`No button "${label}".`);
    }
    return found;
  }

  it('shows a loading state while the run is read', async () => {
    const fixture = await open();

    expect(root(fixture).querySelector('rm-loading-state')).not.toBeNull();
    expect(requireElement(root(fixture), 'h2', HTMLElement).textContent).toBe('Plan');
  });

  it('points to the blueprint when the project has no run', async () => {
    await loadRun(null);
    const fixture = await open();

    expect(root(fixture).textContent).toContain('No plan yet');
    expect(requireElement(root(fixture), 'a', HTMLAnchorElement).getAttribute('href')).toBe(
      `/projects/${PROJECT_ID}/blueprint`,
    );
  });

  it('has no plan yet while the run is not Plan ready', async () => {
    await loadRun(planningRun({ status: 'AwaitingBlueprintReview' }));
    const fixture = await open();

    expect(root(fixture).textContent).toContain('No plan yet');
  });

  it('shows the plan of a Plan ready run, with its version in the summary', async () => {
    await loadRun(planReady);
    const loading = plan.loadLatest(PROJECT_ID);
    http.expectOne(LATEST_PLAN_URL).flush(planVersion({ number: 2 }));
    await loading;
    const fixture = await open();

    expect(requireElement(root(fixture), 'rm-summary-line', HTMLElement).textContent).toContain(
      'Version 2',
    );
    expect(root(fixture).querySelector('rm-task-breakdown')).not.toBeNull();
    expect(root(fixture).querySelector('rm-utilisation-summary')).not.toBeNull();
  });

  it('says the plan is missing when the API has none for a Plan ready run', async () => {
    await loadRun(planReady);
    const loading = plan.loadLatest(PROJECT_ID);
    http
      .expectOne(LATEST_PLAN_URL)
      .flush(
        { title: 'No plan', status: 404, code: 'Plans.NoPlanYet' },
        { status: 404, statusText: 'Not Found' },
      );
    await loading;
    const fixture = await open();

    expect(root(fixture).textContent).toContain('The plan could not be found.');
    expect(button(fixture, 'Refresh status')).toBeTruthy();
  });

  describe('when something cannot be read', () => {
    it('reads the run again on Try again when the run failed to load', async () => {
      const loading = planning.loadLatest(PROJECT_ID);
      http.expectOne(LATEST_RUN_URL).flush(null, SERVER_ERROR);
      await loading;
      const fixture = await open();

      button(fixture, 'Try again').click();

      http.expectOne(LATEST_RUN_URL).flush(null, { status: 404, statusText: 'Not Found' });
    });

    it('reads the plan again on Try again when the plan failed to load', async () => {
      await loadRun(planReady);
      const loading = plan.loadLatest(PROJECT_ID);
      http.expectOne(LATEST_PLAN_URL).flush(null, SERVER_ERROR);
      await loading;
      const fixture = await open();
      expect(root(fixture).textContent).toContain('Could not load the plan');

      button(fixture, 'Try again').click();

      http.expectOne(LATEST_PLAN_URL).flush(planVersion());
    });
  });

  it('moves focus to its heading', async () => {
    const fixture = await open();

    fixture.componentInstance.focusHeading();

    expect(document.activeElement).toBe(requireElement(root(fixture), 'h2', HTMLElement));
  });
});
