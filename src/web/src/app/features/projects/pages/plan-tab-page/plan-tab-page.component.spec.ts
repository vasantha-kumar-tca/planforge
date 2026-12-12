import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { PlanFilterBarComponent } from '../../components/plan-filter-bar/plan-filter-bar.component';
import { Router, provideRouter } from '@angular/router';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { setViewport } from '../../../../shared/ui/testing/viewport.testing';
import { ToastService } from '../../../../core/toast/toast.service';
import { DocumentAnnouncer } from '../../data-access/document-announcer.store';
import { EVENT_SOURCE_FACTORY } from '../../data-access/document-events.service';
import { PlanSelectionStore } from '../../data-access/plan-selection.store';
import { WhatIfStore } from '../../data-access/what-if.store';
import { PlanTreeStore } from '../../data-access/plan-tree.store';
import { PlanCommentaryStore } from '../../data-access/plan-commentary.store';
import { PlanRisksStore } from '../../data-access/plan-risks.store';
import { PlanChartViewsStore } from '../../data-access/plan-chart-views.store';
import { PlanVersionsStore } from '../../data-access/plan-versions.store';
import { PlanStore } from '../../data-access/plan.store';
import { PlanningRunStore } from '../../data-access/planning-run.store';
import { PlanningScopeStore } from '../../data-access/planning-scope.store';
import { START_FAILED_MESSAGE } from '../../data-access/planning-messages';
import { type PlanningRun, type PlanningStage } from '../../models/planning.model';
import { FakeEventSources } from '../../testing/fake-event-source.testing';
import { planFilter, planTotals } from '../../testing/plan-hierarchy.testing';
import {
  RUN_ID,
  VERSION_ID,
  planVersion,
  planningRun,
  planningWarning,
  readyCommentary,
} from '../../testing/planning.testing';
import { PROJECT_ID } from '../../testing/projects.testing';
import { noRisks, notRequestedRisks, readyRisks } from '../../testing/risk.testing';
import { MEMBER_ANNA } from '../../testing/plan-hierarchy.testing';
import { PlanTabPageComponent } from './plan-tab-page.component';

const RUNS_URL = `/api/projects/${PROJECT_ID}/planning-runs`;
const LATEST_RUN_URL = `${RUNS_URL}/latest`;
const LATEST_PLAN_URL = `/api/projects/${PROJECT_ID}/plan-versions/latest`;
const COMMENTARY_URL = `/api/projects/${PROJECT_ID}/plan-versions/${VERSION_ID}/commentary`;
const RISK_REVIEW_URL = `/api/projects/${PROJECT_ID}/plan-versions/${VERSION_ID}/risk-review`;
const TEAMS_URL = '/api/resource-pool/teams';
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
        PlanningScopeStore,
        PlanStore,
        PlanChartViewsStore,
        PlanVersionsStore,
        PlanCommentaryStore,
        PlanRisksStore,
        PlanTreeStore,
        PlanSelectionStore,
        WhatIfStore,
        DocumentAnnouncer,
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: EVENT_SOURCE_FACTORY, useValue: new FakeEventSources().factory },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    // The mock location only reaches the router (Back, Close) once the router listens to it.
    TestBed.inject(Router).setUpLocationChangeListener();
    planning = TestBed.inject(PlanningRunStore);
    plan = TestBed.inject(PlanStore);
  });

  afterEach(() => {
    // The page asks for the commentary of every new version; the tests above do not look at it
    // (the commentary tests below answer the request themselves).
    http.match(
      (request) =>
        request.method === 'POST' &&
        (request.url.endsWith('/commentary') || request.url.endsWith('/risk-review')),
    );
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

  /** Stories start closed: open the one above a task so its row is on screen. */
  function reveal(key: string): void {
    TestBed.inject(PlanTreeStore).reveal(key);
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
    expect(root(fixture).querySelector('rm-plan-tree-toolbar')).toBeNull();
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
    expect(root(fixture).querySelector('rm-plan-tree')).not.toBeNull();
    expect(root(fixture).querySelector('rm-people-table')).not.toBeNull();
    expect(root(fixture).querySelector('[role="alert"]')).toBeNull();
    expect(root(fixture).querySelector('[aria-label="Plan actions"]')).not.toBeNull();
  });

  it('shows the warnings of the Plan ready run above the plan', async () => {
    await loadRun(
      planningRun({
        status: 'PlanReady',
        stage: 'AllocatingCapacity',
        warnings: [planningWarning()],
      }),
    );
    const loading = plan.loadLatest(PROJECT_ID);
    http.expectOne(LATEST_PLAN_URL).flush(planVersion({ number: 2 }));
    await loading;
    const fixture = await open();

    expect(root(fixture).querySelector('ul[aria-label="Run warnings"]')?.textContent).toContain(
      'External documentation was unavailable',
    );
  });

  function dialogOf(fixture: ComponentFixture<unknown>): HTMLDialogElement {
    return requireElement(root(fixture), 'rm-plan-node-dialog dialog', HTMLDialogElement);
  }

  /** Close steps back in the history; the router answers on its own turn. */
  async function closed(fixture: ComponentFixture<unknown>): Promise<void> {
    // The browser history answers on a later task than the promises settle() flushes.
    await new Promise<void>((resolve) => {
      setTimeout(resolve);
    });
    await settle();
    await fixture.whenStable();
  }

  function dialogHeading(fixture: ComponentFixture<unknown>): string | undefined {
    return dialogOf(fixture).querySelector('h2')?.textContent.trim();
  }

  it('opens the details of a task in a dialog and closes them with focus back on the row', async () => {
    await loadRun(planReady);
    const loading = plan.loadLatest(PROJECT_ID);
    http.expectOne(LATEST_PLAN_URL).flush(planVersion());
    await loading;
    reveal('T2');

    const fixture = await open();

    requireElement(root(fixture), '[data-name="T2"]', HTMLButtonElement).click();
    await fixture.whenStable();

    expect(dialogOf(fixture).open).toBe(true);
    expect(dialogHeading(fixture)).toBe('Task T2 Build the API');
    expect(TestBed.inject(Router).url).toContain('item=T2');

    requireElement(dialogOf(fixture), '[aria-label="Close details"]', HTMLButtonElement).click();
    await closed(fixture);

    expect(dialogOf(fixture).open).toBe(false);
    expect(TestBed.inject(Router).url).not.toContain('item=');
    expect(document.activeElement).toBe(
      requireElement(root(fixture), 'tr[data-row="T2"]', HTMLElement),
    );
  });

  it('opens a task from an address with ?item= and says so when the plan lacks the item', async () => {
    await loadRun(planReady);
    const loading = plan.loadLatest(PROJECT_ID);
    http.expectOne(LATEST_PLAN_URL).flush(planVersion());
    await loading;
    await TestBed.inject(Router).navigateByUrl('/?item=T404');

    const fixture = await open();
    await fixture.whenStable();

    expect(TestBed.inject(Router).url).not.toContain('item=');
    expect(
      requireElement(root(fixture), '[role="alert"], .error-text', HTMLElement).textContent,
    ).toContain('T404 is not in this plan version, or the filters hide it.');
  });

  it('opens the hours editor from the details dialog', async () => {
    await loadRun(planReady);
    const loading = plan.loadLatest(PROJECT_ID);
    http.expectOne(LATEST_PLAN_URL).flush(planVersion());
    await loading;
    reveal('T2');
    const fixture = await open();
    requireElement(root(fixture), '[data-name="T2"]', HTMLButtonElement).click();
    await fixture.whenStable();

    button(fixture, 'Edit estimate').click();
    await fixture.whenStable();

    expect(dialogOf(fixture).querySelector('#hours-field')).not.toBeNull();
    expect(dialogOf(fixture).open).toBe(true);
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
    reveal('T2');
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
        expect(root(fixture).querySelector('rm-plan-tree')).toBeNull();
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

      expect(root(fixture).querySelector('rm-plan-tree')).not.toBeNull();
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
    async function openDialog(): Promise<ComponentFixture<PlanTabPageComponent>> {
      const fixture = await openPlan();
      button(fixture, 'Start new run').click();
      http.expectOne(TEAMS_URL).flush([
        { id: 'team-payments', name: 'Payments', memberCount: 3 },
        { id: 'team-mobile', name: 'Mobile', memberCount: 2 },
      ]);
      await fixture.whenStable();
      return fixture;
    }

    function dialogButton(fixture: ComponentFixture<unknown>, label: string): HTMLButtonElement {
      const found = Array.from(
        root(fixture).querySelectorAll<HTMLButtonElement>('rm-planning-scope-dialog button'),
      ).find((candidate) => candidate.textContent.trim() === label);
      if (found === undefined) {
        throw new Error(`No dialog button "${label}".`);
      }
      return found;
    }

    it('asks for the scope, starting from the scope of the latest run', async () => {
      await loadRun(
        planningRun({
          status: 'PlanReady',
          stage: 'AllocatingCapacity',
          scope: {
            mode: 'Teams',
            teamIds: ['team-mobile', 'team-deleted'],
            teamNames: ['Mobile', 'Deleted team'],
          },
        }),
      );
      const loading = plan.loadLatest(PROJECT_ID);
      http.expectOne(LATEST_PLAN_URL).flush(planVersion());
      await loading;
      const fixture = await open();

      button(fixture, 'Start new run').click();
      http.expectOne(TEAMS_URL).flush([
        { id: 'team-payments', name: 'Payments', memberCount: 3 },
        { id: 'team-mobile', name: 'Mobile', memberCount: 2 },
      ]);
      await fixture.whenStable();

      const checked = Array.from(
        root(fixture).querySelectorAll<HTMLInputElement>('dialog input:checked'),
      ).map((input) => root(fixture).querySelector(`label[for="${input.id}"]`)?.textContent.trim());
      expect(checked).toEqual(['Teams', expect.stringContaining('Mobile')]);
    });

    it('sends nothing when the dialog is cancelled', async () => {
      const fixture = await openDialog();

      dialogButton(fixture, 'Cancel').click();
      await fixture.whenStable();

      expect(root(fixture).querySelector('rm-planning-scope-dialog')).toBeNull();
    });

    it('goes to the blueprint tab once the new run has started with the confirmed scope', async () => {
      const fixture = await openDialog();
      const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

      dialogButton(fixture, 'Start planning').click();
      const post = http.expectOne({ method: 'POST', url: RUNS_URL });
      expect(post.request.body).toEqual({ mode: 'EntirePool', teamIds: [] });
      post.flush({ runId: 'next' });
      await settle();
      http.expectOne(`${RUNS_URL}/next`).flush(planningRun({ runId: 'next', stage: 'Analysing' }));
      await settle();

      expect(navigate).toHaveBeenCalledWith(['/projects', PROJECT_ID, 'blueprint']);
    });

    it('stays on the plan and shows the message when starting fails', async () => {
      const fixture = await openDialog();
      const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

      dialogButton(fixture, 'Start planning').click();
      http.expectOne({ method: 'POST', url: RUNS_URL }).flush(null, SERVER_ERROR);
      await settle();
      await fixture.whenStable();

      expect(navigate).not.toHaveBeenCalled();
      expect(requireElement(root(fixture), '[role="alert"]', HTMLElement).textContent).toContain(
        START_FAILED_MESSAGE,
      );
      expect(root(fixture).querySelector('rm-plan-tree')).not.toBeNull();
    });
  });

  describe('focus after an estimate is saved', () => {
    const CHANGE_URL = `/api/projects/${PROJECT_ID}/plan-versions/${VERSION_ID}/estimate-changes`;

    async function saveEditedEstimate(): Promise<ComponentFixture<PlanTabPageComponent>> {
      const fixture = await openPlan();
      requireElement(root(fixture), '[data-edit="T2"]', HTMLButtonElement).click();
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
        requireElement(dialogOf(fixture), '[data-edit-estimate]', HTMLButtonElement),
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

  describe('the tree, the filters and the panel by level', () => {
    const FILTERED_URL = `/api/projects/${PROJECT_ID}/plan-versions/${VERSION_ID}`;

    it('opens the details of an epic and of a story, without an Edit estimate button', async () => {
      const fixture = await openPlan();

      requireElement(root(fixture), '[data-name="E1"]', HTMLButtonElement).click();
      await fixture.whenStable();
      expect(dialogHeading(fixture)).toBe('Epic E1 Foundations');
      expect(dialogOf(fixture).querySelector('rm-epic-details')).not.toBeNull();

      requireElement(dialogOf(fixture), '[aria-label="Close details"]', HTMLButtonElement).click();
      await closed(fixture);
      requireElement(root(fixture), '[data-name="S1.2"]', HTMLButtonElement).click();
      await fixture.whenStable();
      expect(dialogHeading(fixture)).toBe('Story S1.2 Services');
      expect(() => button(fixture, 'Edit estimate')).toThrow();
    });

    it('moves from a task to its story in the same dialog with the breadcrumb', async () => {
      const fixture = await openPlan();
      requireElement(root(fixture), '[data-name="T2"]', HTMLButtonElement).click();
      await fixture.whenStable();

      requireElement(dialogOf(fixture), '.crumbs button:last-of-type', HTMLButtonElement).click();
      await fixture.whenStable();

      expect(dialogHeading(fixture)).toBe('Story S1.2 Services');
      expect(TestBed.inject(Router).url).toContain('item=S1.2');
    });

    it('shows the filter bar and the plan the API returns for the filters, with n of m', async () => {
      const fixture = await openPlan();
      expect(root(fixture).querySelector('rm-plan-filter-bar')).not.toBeNull();

      fixture.debugElement
        .query(By.directive(PlanFilterBarComponent))
        .triggerEventHandler('filtersChanged', { q: 'api' });
      http
        .expectOne(`${FILTERED_URL}?q=api`)
        .flush(planVersion({ filter: planFilter({ q: 'api', matchedTaskCount: 1 }) }));
      await settle();
      await fixture.whenStable();

      expect(root(fixture).querySelector('rm-plan-summary')?.textContent).toContain(
        'Showing 1 of 3 tasks',
      );
    });

    it('says no tasks match and offers Clear filters, which returns focus to the search', async () => {
      const fixture = await openPlan();
      const filtering = plan.applyFilter({ q: 'zzz' });
      http
        .expectOne(`${FILTERED_URL}?q=zzz`)
        .flush(planVersion({ epics: [], filter: planFilter({ q: 'zzz', matchedTaskCount: 0 }) }));
      await filtering;
      await fixture.whenStable();

      expect(root(fixture).textContent).toContain('No tasks match these filters');
      expect(root(fixture).querySelector('rm-plan-tree')).toBeNull();
      expect(root(fixture).querySelector('rm-plan-tree-toolbar')).toBeNull();

      requireElement(root(fixture), 'rm-empty-state button', HTMLButtonElement).click();
      http.expectOne(FILTERED_URL).flush(planVersion());
      await settle();
      await fixture.whenStable();

      expect(root(fixture).querySelector('rm-plan-tree')).not.toBeNull();
      expect(root(fixture).querySelector('input[id$="-search"]')).not.toBeNull();
      expect(document.activeElement).toBe(root(fixture).querySelector('input[id$="-search"]'));
    });

    it('moves focus to the search when Clear filters in the bar is used, as the button goes away', async () => {
      const fixture = await openPlan();
      const filtering = plan.applyFilter({ q: 'api' });
      http
        .expectOne(`${FILTERED_URL}?q=api`)
        .flush(planVersion({ filter: planFilter({ q: 'api', matchedTaskCount: 1 }) }));
      await filtering;
      await fixture.whenStable();
      button(fixture, 'Clear filters').focus();

      button(fixture, 'Clear filters').click();
      http.expectOne(FILTERED_URL).flush(planVersion());
      await settle();
      await fixture.whenStable();

      expect(() => button(fixture, 'Clear filters')).toThrow();
      expect(document.activeElement).toBe(root(fixture).querySelector('input[id$="-search"]'));
    });

    it('keeps Start new run and the pencils available while the filters are being read', async () => {
      const fixture = await openPlan();
      const filtering = plan.applyFilter({ q: 'api' });
      await fixture.whenStable();

      expect(button(fixture, 'Start new run').disabled).toBe(false);
      expect(root(fixture).querySelector<HTMLButtonElement>('[data-edit="T2"]')?.disabled).toBe(
        false,
      );

      http.expectOne(`${FILTERED_URL}?q=api`).flush(planVersion());
      await filtering;
    });

    it('puts the tree toolbar directly before the tree and none of its buttons in the filter bar', async () => {
      const fixture = await openPlan();

      const toolbar = requireElement(root(fixture), 'rm-plan-tree-toolbar', HTMLElement);
      expect(toolbar.nextElementSibling?.tagName).toBe('RM-PLAN-TREE');
      expect(root(fixture).querySelector('rm-plan-filter-bar')?.textContent).not.toContain(
        'Expand all',
      );
    });

    it('expands and collapses the tree from the toolbar', async () => {
      const fixture = await openPlan();
      const expandAll = requireElement(
        root(fixture),
        'button[aria-label="Expand all epics and stories"]',
        HTMLButtonElement,
      );
      const collapseAll = requireElement(
        root(fixture),
        'button[aria-label="Collapse all epics"]',
        HTMLButtonElement,
      );
      const expanded = (): number =>
        root(fixture).querySelectorAll('rm-plan-tree tr[aria-expanded="true"]').length;

      collapseAll.click();
      await fixture.whenStable();
      expect(expanded()).toBe(0);

      expandAll.click();
      await fixture.whenStable();
      expect(expanded()).toBeGreaterThan(0);
    });

    it('drops the epic and story counts from the summary below 600px', async () => {
      const fixture = await openPlan();

      expect(root(fixture).querySelector('rm-plan-summary')?.textContent).not.toContain('epics');
    });

    it('shows the epic and story counts from 600px', async () => {
      setViewport('medium');
      const fixture = await openPlan();

      expect(root(fixture).querySelector('rm-plan-summary')?.textContent).toContain('2 epics');
    });

    it('keeps the plan and offers Try again when the filters could not be applied', async () => {
      const fixture = await openPlan();
      const filtering = plan.applyFilter({ q: 'api' });
      http.expectOne(`${FILTERED_URL}?q=api`).flush(null, SERVER_ERROR);
      await filtering;
      await fixture.whenStable();

      expect(requireElement(root(fixture), '[role="alert"]', HTMLElement).textContent).toContain(
        'Try again',
      );
      button(fixture, 'Try again').click();

      http.expectOne(`${FILTERED_URL}?q=api`).flush(planVersion());
    });

    it('shows an empty state instead of the tree and the filters for a plan without tasks', async () => {
      await loadRun(planReady);
      const loading = plan.loadLatest(PROJECT_ID);
      http
        .expectOne(LATEST_PLAN_URL)
        .flush(planVersion({ totals: planTotals({ taskCount: 0 }), epics: [] }));
      await loading;
      const fixture = await open();

      expect(root(fixture).textContent).toContain('This plan has no tasks.');
      expect(root(fixture).textContent).toContain('Use Start new run below.');
      expect(root(fixture).querySelector('rm-plan-tree')).toBeNull();
      expect(root(fixture).querySelector('rm-plan-tree-toolbar')).toBeNull();
      expect(root(fixture).querySelector('rm-plan-filter-bar')).toBeNull();
    });

    it('announces and moves focus to the story when a saved task no longer matches', async () => {
      const fixture = await openPlan();
      const filtering = plan.applyFilter({ status: 'SkillGap' });
      http.expectOne(`${FILTERED_URL}?status=SkillGap`).flush(planVersion());
      await filtering;
      plan.startEdit('T2');
      const saving = plan.changeEstimate('T2', 24);
      http
        .expectOne(`${FILTERED_URL}/estimate-changes?status=SkillGap`)
        .flush(planVersion({ number: 2, epics: planVersion().epics.slice(1) }), {
          status: 201,
          statusText: 'Created',
        });
      await saving;
      await fixture.whenStable();

      expect(root(fixture).querySelector('rm-plan-tree')).not.toBeNull();
    });
  });

  describe('the view and the filters in the address', () => {
    const FILTERED_URL = `/api/projects/${PROJECT_ID}/plan-versions/${VERSION_ID}`;

    async function openAt(
      queryParams: Record<string, string>,
    ): Promise<ComponentFixture<PlanTabPageComponent>> {
      await TestBed.inject(Router).navigate([], { queryParams });
      return await openPlan();
    }

    it('shows the filtered plan when the address has filters', async () => {
      const fixture = await openAt({ q: 'api' });
      await settle();

      http
        .expectOne(`${FILTERED_URL}?q=api`)
        .flush(planVersion({ filter: planFilter({ q: 'api', matchedTaskCount: 1 }) }));
      await settle();
      await fixture.whenStable();

      expect(plan.filter()).toEqual({ q: 'api' });
      expect(root(fixture).querySelector('rm-plan-summary')?.textContent).toContain(
        'Showing 1 of 3 tasks',
      );
    });

    it('ignores an address without filters', async () => {
      await openAt({});

      expect(plan.isFiltered()).toBe(false);
    });

    it('writes the filters to the address without adding a history entry', async () => {
      const fixture = await openPlan();
      const navigate = vi.spyOn(TestBed.inject(Router), 'navigate');

      fixture.debugElement
        .query(By.directive(PlanFilterBarComponent))
        .triggerEventHandler('filtersChanged', { q: 'api' });
      http
        .expectOne(`${FILTERED_URL}?q=api`)
        .flush(planVersion({ filter: planFilter({ q: 'api', matchedTaskCount: 1 }) }));
      await settle();

      expect(navigate).toHaveBeenCalledWith(
        [],
        expect.objectContaining({
          queryParams: { q: 'api', assignee: undefined, layer: undefined, status: undefined },
          replaceUrl: true,
        }),
      );
    });

    it('shows the four charts, and neither the tree, the people table nor a panel, for ?view=charts', async () => {
      const fixture = await openAt({ view: 'charts' });

      const headings = Array.from(root(fixture).querySelectorAll('rm-plan-charts h3')).map(
        (heading) => heading.textContent,
      );
      expect(headings).toEqual([
        'Hours by epic',
        'People load',
        'Hours by layer',
        'Hours by skill',
      ]);
      expect(root(fixture).querySelector('rm-plan-tree')).toBeNull();
      expect(root(fixture).querySelector('rm-people-table')).toBeNull();
      expect(root(fixture).querySelector('rm-details-panel')).toBeNull();
      expect(root(fixture).querySelector('rm-plan-tree-toolbar')).toBeNull();
      expect(() => button(fixture, 'Expand all')).toThrow();
    });

    it('switches between Breakdown and Charts, keeping focus on the switch', async () => {
      const fixture = await openPlan();
      const charts = button(fixture, 'Charts');
      charts.focus();

      charts.click();
      await fixture.whenStable();

      expect(root(fixture).querySelector('rm-plan-charts')).not.toBeNull();
      expect(button(fixture, 'Charts').getAttribute('aria-pressed')).toBe('true');
      expect(document.activeElement).toBe(button(fixture, 'Charts'));

      button(fixture, 'Breakdown').click();
      await fixture.whenStable();

      expect(root(fixture).querySelector('rm-plan-tree')).not.toBeNull();
      expect(root(fixture).querySelector('rm-plan-charts')).toBeNull();
    });

    it('drops the open item from the address when switching to Charts, and closes the dialog', async () => {
      const fixture = await openPlan();
      requireElement(root(fixture), '[data-name="T2"]', HTMLButtonElement).click();
      await fixture.whenStable();
      expect(TestBed.inject(Router).url).toContain('item=T2');

      dialogOf(fixture).dispatchEvent(new Event('cancel', { cancelable: true }));
      await closed(fixture);
      requireElement(root(fixture), '[data-name="T2"]', HTMLButtonElement).click();
      await fixture.whenStable();
      button(fixture, 'Charts').click();
      await fixture.whenStable();

      expect(TestBed.inject(Router).url).toContain('view=charts');
      expect(TestBed.inject(Router).url).not.toContain('item=');
      expect(root(fixture).querySelector('rm-plan-node-dialog')).toBeNull();
    });

    it('keeps a chart in table view after leaving and returning to the Charts view', async () => {
      const fixture = await openAt({ view: 'charts' });

      button(fixture, 'Table view').click();
      await fixture.whenStable();
      button(fixture, 'Breakdown').click();
      await fixture.whenStable();
      button(fixture, 'Charts').click();
      await fixture.whenStable();

      expect(TestBed.inject(PlanChartViewsStore).tableViews().has('epic')).toBe(true);
      expect(button(fixture, 'Table view').getAttribute('aria-pressed')).toBe('true');
    });

    it('shows one empty state for the view when no task matches', async () => {
      const fixture = await openAt({ view: 'charts' });
      const filtering = plan.applyFilter({ q: 'zzz' });
      http
        .expectOne(`${FILTERED_URL}?q=zzz`)
        .flush(planVersion({ epics: [], filter: planFilter({ q: 'zzz', matchedTaskCount: 0 }) }));
      await filtering;
      await fixture.whenStable();

      expect(root(fixture).textContent).toContain('No tasks match these filters');
      expect(root(fixture).querySelector('rm-plan-charts')).toBeNull();
      expect(root(fixture).querySelectorAll('rm-empty-state button')).toHaveLength(1);
    });
  });

  describe('commentary', () => {
    const APPLY_URL = `/api/projects/${PROJECT_ID}/plan-versions/${VERSION_ID}/suggestions/SG1/apply`;

    function suggestionText(fixture: ComponentFixture<unknown>): string {
      return root(fixture).querySelector('rm-allocation-commentary')?.textContent ?? '';
    }

    it('asks once for the explanations and shows the suggestions', async () => {
      const fixture = await openPlan();
      await settle();

      const request = http.expectOne(COMMENTARY_URL);
      expect(request.request.method).toBe('POST');
      expect(suggestionText(fixture)).toContain('Writing explanations');
      request.flush(readyCommentary());
      await settle();
      await fixture.whenStable();

      expect(suggestionText(fixture)).toContain('Ben can take T1 so Anna has room for T2.');
      expect(root(fixture).querySelector('rm-allocation-commentary button.apply')).not.toBeNull();
    });

    it('says so, and offers a retry, when the explanations are unavailable', async () => {
      const fixture = await openPlan();
      await settle();

      http.expectOne(COMMENTARY_URL).flush(null, { status: 503, statusText: 'Unavailable' });
      await settle();
      await fixture.whenStable();

      expect(suggestionText(fixture)).toContain('unavailable right now');
      expect(button(fixture, 'Try again')).toBeTruthy();
    });

    it('moves focus to the disclosure while Try again waits, as the button is gone', async () => {
      const fixture = await openPlan();
      await settle();
      http.expectOne(COMMENTARY_URL).flush(null, { status: 503, statusText: 'Unavailable' });
      await settle();
      await fixture.whenStable();

      button(fixture, 'Try again').click();
      await fixture.whenStable();

      expect(root(fixture).textContent).not.toContain('Try again');
      expect(document.activeElement).toBe(
        requireElement(root(fixture), 'rm-allocation-commentary button.disclosure', HTMLElement),
      );
      http.expectOne(COMMENTARY_URL).flush(readyCommentary());
    });

    it('applies a suggestion and floats the line that says how to undo it as a toast', async () => {
      const fixture = await openPlan();
      await settle();
      http.expectOne(COMMENTARY_URL).flush(readyCommentary());
      await settle();
      await fixture.whenStable();

      button(fixture, 'Apply').click();
      await settle();
      const request = http.expectOne(APPLY_URL);
      request.flush(planVersion({ number: 2 }), { status: 201, statusText: 'Created' });
      await settle();
      await fixture.whenStable();

      expect(TestBed.inject(ToastService).toast()?.text).toContain('Applied suggestion SG1.');
      expect(TestBed.inject(ToastService).toast()?.text).toContain('unpin T1');
    });
  });

  describe('gaps and risks', () => {
    async function openWithRisks(
      risks = notRequestedRisks(),
    ): Promise<ComponentFixture<PlanTabPageComponent>> {
      await loadRun(planReady);
      const loading = plan.loadLatest(PROJECT_ID);
      http.expectOne(LATEST_PLAN_URL).flush(planVersion({ risks }));
      await loading;
      reveal('T2');
      const fixture = await open();
      await settle();
      return fixture;
    }

    function regionText(fixture: ComponentFixture<unknown>): string {
      return root(fixture).querySelector('rm-risk-findings-list')?.textContent ?? '';
    }

    it('shows the region above the suggestions, with the findings at once', async () => {
      const fixture = await openWithRisks();
      http.expectOne(RISK_REVIEW_URL);

      const regions = Array.from(
        root(fixture).querySelectorAll('rm-risk-findings-list, rm-allocation-commentary'),
      ).map((element) => element.tagName.toLowerCase());

      expect(regions).toEqual(['rm-risk-findings-list', 'rm-allocation-commentary']);
      expect(regionText(fixture)).toContain('Gaps and risks (5)');
      expect(regionText(fixture)).toContain('T3 Design the dashboard');
    });

    it('asks once for the explanations and shows the answer', async () => {
      const fixture = await openWithRisks();

      const request = http.expectOne(RISK_REVIEW_URL);
      expect(request.request.method).toBe('POST');
      expect(regionText(fixture)).toContain('Explanation coming…');
      request.flush(readyRisks());
      await settle();
      await fixture.whenStable();

      expect(regionText(fixture)).toContain('No one has Angular 4.');
      expect(regionText(fixture)).toContain('Hire');
    });

    it('sends nothing when the version already has its explanations', async () => {
      const fixture = await openWithRisks(readyRisks());

      http.expectNone(RISK_REVIEW_URL);
      expect(regionText(fixture)).toContain('No one has Angular 4.');
    });

    it('shows an empty state when the version has no findings', async () => {
      const fixture = await openWithRisks(noRisks());

      expect(regionText(fixture)).toContain('No gaps or risks in this version.');
    });

    it('keeps the findings, says so, and moves focus while Try again waits', async () => {
      const fixture = await openWithRisks();
      http.expectOne(RISK_REVIEW_URL).flush(null, { status: 503, statusText: 'Unavailable' });
      await settle();
      await fixture.whenStable();

      expect(regionText(fixture)).toContain('Explanations unavailable.');
      expect(regionText(fixture)).toContain('T3 Design the dashboard');
      const retry = Array.from(
        root(fixture).querySelectorAll<HTMLButtonElement>('rm-risk-findings-list button'),
      ).find((candidate) => candidate.textContent.trim() === 'Try again');
      retry?.click();
      await fixture.whenStable();

      expect(document.activeElement).toBe(
        requireElement(root(fixture), 'rm-risk-findings-list button.disclosure', HTMLElement),
      );
      http.expectOne(RISK_REVIEW_URL).flush(readyRisks());
    });

    it('moves focus to the row of the person a finding names', async () => {
      const fixture = await openWithRisks(readyRisks());

      const memberButton = Array.from(
        root(fixture).querySelectorAll<HTMLButtonElement>('rm-risk-findings-list button.link'),
      ).find((candidate) => candidate.textContent.includes('Anna Berg'));
      memberButton?.click();
      await settle();
      await fixture.whenStable();

      expect(document.activeElement?.id).toBe(`member-${MEMBER_ANNA}`);
    });

    it('shows the person row from Charts by switching to Breakdown', async () => {
      const fixture = await openWithRisks(readyRisks());
      await TestBed.inject(Router).navigateByUrl('/?view=charts');
      await fixture.whenStable();

      const memberButton = Array.from(
        root(fixture).querySelectorAll<HTMLButtonElement>('rm-risk-findings-list button.link'),
      ).find((candidate) => candidate.textContent.includes('Anna Berg'));
      memberButton?.click();
      await settle();
      await fixture.whenStable();
      await fixture.whenStable();

      expect(TestBed.inject(Router).url).not.toContain('view=charts');
      expect(document.activeElement?.id).toBe(`member-${MEMBER_ANNA}`);
    });

    describe('the task lists of bus factor and bottleneck findings', () => {
      function toggleOf(fixture: ComponentFixture<unknown>, label: string): HTMLButtonElement {
        const found = Array.from(
          root(fixture).querySelectorAll<HTMLButtonElement>('rm-risk-findings-list button.toggle'),
        ).find((candidate) => candidate.textContent.includes(label));
        if (found === undefined) {
          throw new Error(`No toggle "${label}".`);
        }
        return found;
      }

      it('opens the bottleneck list with the titles of the plan tasks', async () => {
        const fixture = await openWithRisks();
        http.expectOne(RISK_REVIEW_URL);

        toggleOf(fixture, 'Blocks 3 tasks').click();
        await fixture.whenStable();

        const list = requireElement(
          root(fixture),
          '#' + (toggleOf(fixture, 'Blocks 3 tasks').getAttribute('aria-controls') ?? ''),
          HTMLElement,
        );
        expect(toggleOf(fixture, 'Blocks 3 tasks').getAttribute('aria-expanded')).toBe('true');
        expect(list.hidden).toBe(false);
        expect(list.querySelectorAll('li')).toHaveLength(3);
        expect(list.textContent).toContain('T2 ');
      });

      it('closes the lists again when a new plan version arrives', async () => {
        const fixture = await openWithRisks();
        http.expectOne(RISK_REVIEW_URL);
        toggleOf(fixture, '2 tasks').click();
        await fixture.whenStable();
        expect(toggleOf(fixture, '2 tasks').getAttribute('aria-expanded')).toBe('true');

        const loading = plan.loadLatest(PROJECT_ID);
        http
          .expectOne(LATEST_PLAN_URL)
          .flush(planVersion({ versionId: 'next-version', risks: readyRisks('next-version') }));
        await loading;
        await fixture.whenStable();

        expect(toggleOf(fixture, '2 tasks').getAttribute('aria-expanded')).toBe('false');
      });
    });

    it('opens the task of a finding in the node dialog', async () => {
      const fixture = await openWithRisks(readyRisks());

      const taskButton = Array.from(
        root(fixture).querySelectorAll<HTMLButtonElement>('rm-risk-findings-list button.link'),
      ).find((candidate) => candidate.textContent.includes('T1 Set up the database'));
      taskButton?.click();
      await settle();
      await fixture.whenStable();

      expect(TestBed.inject(Router).url).toContain('item=T1');
    });
  });

  it('moves focus to its heading', async () => {
    const fixture = await open();

    fixture.componentInstance.focusHeading();

    expect(document.activeElement).toBe(requireElement(root(fixture), 'h2', HTMLElement));
  });
});
