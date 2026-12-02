import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { DocumentAnnouncer } from '../../data-access/document-announcer.store';
import { EVENT_SOURCE_FACTORY } from '../../data-access/document-events.service';
import { PlanStore } from '../../data-access/plan.store';
import { PlanningRunStore } from '../../data-access/planning-run.store';
import { START_FAILED_MESSAGE } from '../../data-access/planning-messages';
import { type PlanningRun, type PlanningStage } from '../../models/planning.model';
import { FakeEventSources } from '../../testing/fake-event-source.testing';
import { RUN_ID, VERSION_ID, planVersion, planningRun } from '../../testing/planning.testing';
import { PROJECT_ID } from '../../testing/projects.testing';
import { PlanTabPageComponent } from './plan-tab-page.component';

const RUNS_URL = `/api/projects/${PROJECT_ID}/planning-runs`;
const LATEST_RUN_URL = `${RUNS_URL}/latest`;
const LATEST_PLAN_URL = `/api/projects/${PROJECT_ID}/plan-versions/latest`;
const SERVER_ERROR = { status: 500, statusText: 'Error' };
const CONFLICT = { status: 409, statusText: 'Conflict' };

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

    expect(root(fixture).querySelector('rm-skeleton-rows')).not.toBeNull();
    expect(requireElement(root(fixture), 'h2', HTMLElement).textContent).toBe('Plan');
  });

  it('points to the blueprint when the project has no run', async () => {
    await loadRun(null);
    const fixture = await open();

    expect(root(fixture).textContent).toContain(
      'The plan appears after you approve the blueprint.',
    );
    expect(requireElement(root(fixture), 'a', HTMLAnchorElement).getAttribute('href')).toBe(
      `/projects/${PROJECT_ID}/blueprint`,
    );
  });

  it('has no plan yet while the run is not Plan ready', async () => {
    await loadRun(planningRun({ status: 'AwaitingBlueprintReview' }));
    const fixture = await open();

    expect(root(fixture).textContent).toContain(
      'The plan appears after you approve the blueprint.',
    );
  });

  it('shows the plan of a Plan ready run, with a summary, the tasks and the people', async () => {
    await loadRun(planReady);
    const loading = plan.loadLatest(PROJECT_ID);
    http.expectOne(LATEST_PLAN_URL).flush(planVersion({ number: 2 }));
    await loading;
    const fixture = await open();

    expect(requireElement(root(fixture), 'rm-plan-summary', HTMLElement).textContent).toContain(
      '3 tasks',
    );
    expect(root(fixture).querySelector('rm-task-table')).not.toBeNull();
    expect(root(fixture).querySelector('rm-people-table')).not.toBeNull();
    expect(root(fixture).querySelector('[role="alert"]')).toBeNull();
    expect(root(fixture).querySelector('[aria-label="Plan actions"]')).not.toBeNull();
  });

  it('opens the details of a task in the panel and closes them with focus back on the row', async () => {
    await loadRun(planReady);
    const loading = plan.loadLatest(PROJECT_ID);
    http.expectOne(LATEST_PLAN_URL).flush(planVersion());
    await loading;
    const fixture = await open();

    requireElement(root(fixture), '[data-task="T2"]', HTMLButtonElement).click();
    await fixture.whenStable();

    expect(root(fixture).querySelector('rm-task-details h3')?.textContent).toBe('T2 Build the API');
    expect(
      requireElement(root(fixture), '[data-task="T2"]', HTMLButtonElement).getAttribute(
        'aria-expanded',
      ),
    ).toBe('true');

    requireElement(root(fixture), '[aria-label="Close details"]', HTMLButtonElement).click();
    await fixture.whenStable();

    expect(root(fixture).querySelector('rm-task-details')).toBeNull();
    expect(document.activeElement).toBe(
      requireElement(root(fixture), '[data-task="T2"]', HTMLButtonElement),
    );
  });

  it('opens the hours editor from the details panel', async () => {
    await loadRun(planReady);
    const loading = plan.loadLatest(PROJECT_ID);
    http.expectOne(LATEST_PLAN_URL).flush(planVersion());
    await loading;
    const fixture = await open();
    requireElement(root(fixture), '[data-task="T2"]', HTMLButtonElement).click();
    await fixture.whenStable();

    button(fixture, 'Edit estimate').click();
    await fixture.whenStable();

    expect(root(fixture).querySelector('#hours-field')).not.toBeNull();
    expect(root(fixture).querySelector('rm-task-details')).toBeNull();
  });

  it('shows no alert on a loaded plan and an alert when the estimate cannot be saved', async () => {
    await loadRun(planReady);
    const loading = plan.loadLatest(PROJECT_ID);
    http.expectOne(LATEST_PLAN_URL).flush(planVersion());
    await loading;
    const fixture = await open();
    expect(root(fixture).querySelector('[role="alert"]')).toBeNull();

    plan.startEdit('T1');
    const saving = plan.changeEstimate('T1', 12);
    http.expectOne((request) => request.url.includes('estimate-changes')).flush(null, SERVER_ERROR);
    await saving;
    await fixture.whenStable();

    expect(root(fixture).querySelector('[role="alert"]')).not.toBeNull();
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

  /** Lets the stores' promises run a few hops, after the test flushed a request. */
  async function settle(): Promise<void> {
    for (let hop = 0; hop < 10; hop++) {
      await Promise.resolve();
    }
  }

  async function openPlan(): Promise<ComponentFixture<PlanTabPageComponent>> {
    await loadRun(planReady);
    const loading = plan.loadLatest(PROJECT_ID);
    http.expectOne(LATEST_PLAN_URL).flush(planVersion());
    await loading;
    return await open();
  }

  describe('live progress after approval', () => {
    it.each<[PlanningStage]>([['ApplyingDecision'], ['DecomposingTasks'], ['AllocatingCapacity']])(
      'shows the running run while it is at %s',
      async (stage) => {
        await loadRun(planningRun({ status: 'Running', stage }));
        const fixture = await open();

        expect(root(fixture).querySelector('rm-planning-run-panel')).not.toBeNull();
        expect(root(fixture).textContent).not.toContain('No plan yet');
        expect(root(fixture).textContent).toContain('Building the plan…');
        expect(root(fixture).querySelector('rm-task-table')).toBeNull();
      },
    );

    it('lists the task stages for a run that is breaking the work into tasks', async () => {
      await loadRun(planningRun({ status: 'Running', stage: 'DecomposingTasks' }));
      const fixture = await open();

      expect(root(fixture).textContent).toContain('Blueprint approved');
      expect(root(fixture).textContent).toContain('Breaking the work into tasks…');
    });

    it.each<[PlanningRun]>([
      [planningRun({ status: 'Running', stage: 'Analysing' })],
      [planningRun({ status: 'Running', stage: 'DesigningBlueprint' })],
      [planningRun({ status: 'AwaitingBlueprintReview', stage: 'DesigningBlueprint' })],
    ])('says "No plan yet" before the blueprint is approved (%#)', async (run) => {
      await loadRun(run);
      const fixture = await open();

      expect(root(fixture).querySelector('rm-planning-run-panel')).toBeNull();
      expect(root(fixture).textContent).toContain('No plan yet');
      expect(root(fixture).textContent).toContain(
        'The plan appears after you approve the blueprint.',
      );
    });

    it('shows the failure and Retry for a run that failed after approval', async () => {
      await loadRun(
        planningRun({
          status: 'Failed',
          stage: 'AllocatingCapacity',
          canRetry: true,
          failure: { code: 'Planning.Failed', message: 'The allocation failed.' },
        }),
      );
      const fixture = await open();

      expect(root(fixture).textContent).toContain('Planning failed');
      expect(root(fixture).textContent).toContain('The allocation failed.');
      expect(button(fixture, 'Retry')).toBeTruthy();
    });

    it('moves focus to the heading when the plan arrives while the user watches', async () => {
      await loadRun(planningRun({ status: 'Running', stage: 'AllocatingCapacity' }));
      const fixture = await open();

      const refreshing = planning.refreshStatus();
      http.expectOne(`${RUNS_URL}/${RUN_ID}`).flush(planReady);
      await refreshing;
      await fixture.whenStable();
      const loading = plan.loadLatest(PROJECT_ID);
      http.expectOne(LATEST_PLAN_URL).flush(planVersion());
      await loading;
      await fixture.whenStable();

      expect(root(fixture).querySelector('rm-task-table')).not.toBeNull();
      expect(document.activeElement).toBe(requireElement(root(fixture), 'h2', HTMLElement));
    });

    it('leaves focus alone when the plan arrives and the user is elsewhere', async () => {
      await loadRun(planningRun({ status: 'Running', stage: 'AllocatingCapacity' }));
      const fixture = await open();
      const elsewhere = document.createElement('button');
      document.body.append(elsewhere);
      elsewhere.focus();

      const refreshing = planning.refreshStatus();
      http.expectOne(`${RUNS_URL}/${RUN_ID}`).flush(planReady);
      await refreshing;
      const loading = plan.loadLatest(PROJECT_ID);
      http.expectOne(LATEST_PLAN_URL).flush(planVersion());
      await loading;
      await fixture.whenStable();

      expect(document.activeElement).toBe(elsewhere);
    });
  });

  describe('starting a new run', () => {
    it('goes to the blueprint tab once the new run has started', async () => {
      const fixture = await openPlan();
      const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

      button(fixture, 'Start new run').click();
      http.expectOne({ method: 'POST', url: RUNS_URL }).flush({ runId: 'next' });
      await settle();
      http.expectOne(`${RUNS_URL}/next`).flush(planningRun({ runId: 'next', stage: 'Analysing' }));
      await settle();

      expect(navigate).toHaveBeenCalledWith(['/projects', PROJECT_ID, 'blueprint']);
    });

    it('stays on the plan and shows the message when starting fails', async () => {
      const fixture = await openPlan();
      const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

      button(fixture, 'Start new run').click();
      http.expectOne({ method: 'POST', url: RUNS_URL }).flush(null, SERVER_ERROR);
      await settle();
      await fixture.whenStable();

      expect(navigate).not.toHaveBeenCalled();
      expect(requireElement(root(fixture), '[role="alert"]', HTMLElement).textContent).toContain(
        START_FAILED_MESSAGE,
      );
      expect(root(fixture).querySelector('rm-task-table')).not.toBeNull();
    });
  });

  describe('focus after an estimate is saved', () => {
    const CHANGE_URL = `/api/projects/${PROJECT_ID}/plan-versions/${VERSION_ID}/estimate-changes`;

    async function saveEditedEstimate(): Promise<ComponentFixture<PlanTabPageComponent>> {
      const fixture = await openPlan();
      plan.startEdit('T2');
      await fixture.whenStable();
      const field = requireElement(root(fixture), '#hours-field', HTMLInputElement);
      field.value = '24';
      field.dispatchEvent(new Event('input'));
      requireElement(
        root(fixture),
        '[aria-label="Save estimate for T2"]',
        HTMLButtonElement,
      ).click();
      return fixture;
    }

    it('returns to the Edit button after a save', async () => {
      const fixture = await saveEditedEstimate();

      http
        .expectOne(CHANGE_URL)
        .flush(planVersion({ number: 2 }), { status: 201, statusText: 'Created' });
      await settle();
      await fixture.whenStable();

      expect(document.activeElement).toBe(
        requireElement(root(fixture), '[data-edit="T2"]', HTMLButtonElement),
      );
    });

    it('returns to the hours field when the API refuses the value', async () => {
      const fixture = await saveEditedEstimate();

      http.expectOne(CHANGE_URL).flush(
        {
          title: 'Validation failed',
          status: 400,
          errors: { estimatedHours: ['Hours must be above 0 and at most 80.'] },
        },
        { status: 400, statusText: 'Bad Request' },
      );
      await settle();
      await fixture.whenStable();

      expect(document.activeElement).toBe(
        requireElement(root(fixture), '#hours-field', HTMLInputElement),
      );
    });

    it('moves to the page heading when the latest plan was read again', async () => {
      const fixture = await saveEditedEstimate();

      http
        .expectOne(CHANGE_URL)
        .flush({ title: 'Stale', status: 409, code: 'Plans.VersionStale' }, CONFLICT);
      await settle();
      http.expectOne(LATEST_PLAN_URL).flush(planVersion({ number: 3, versionId: 'newer' }));
      await settle();
      await fixture.whenStable();

      expect(document.activeElement).toBe(requireElement(root(fixture), 'h2', HTMLElement));
    });

    it('moves to the link in the alert when the project is gone', async () => {
      const fixture = await saveEditedEstimate();

      http
        .expectOne(CHANGE_URL)
        .flush({ title: 'Not found', status: 404 }, { status: 404, statusText: 'Not Found' });
      await settle();
      await fixture.whenStable();

      const link = requireElement(root(fixture), '[role="alert"] a', HTMLAnchorElement);
      expect(link.textContent).toContain('Back to projects');
      expect(document.activeElement).toBe(link);
    });
  });

  it('moves focus to its heading', async () => {
    const fixture = await open();

    fixture.componentInstance.focusHeading();

    expect(document.activeElement).toBe(requireElement(root(fixture), 'h2', HTMLElement));
  });
});
