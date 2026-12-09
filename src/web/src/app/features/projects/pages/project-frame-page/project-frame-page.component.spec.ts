import { provideHttpClient } from '@angular/common/http';
import { ToastService } from '../../../../core/toast/toast.service';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component, type ElementRef, viewChild } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Title } from '@angular/platform-browser';
import {
  Router,
  provideRouter,
  withComponentInputBinding,
  withRouterConfig,
} from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { BlueprintReviewStore } from '../../data-access/blueprint-review.store';
import { DocumentAnnouncer } from '../../data-access/document-announcer.store';
import { EVENT_SOURCE_FACTORY } from '../../data-access/document-events.service';
import { uploadingRow } from '../../data-access/document-row';
import { DocumentRowsStore } from '../../data-access/document-rows.store';
import { ProjectFormStore } from '../../data-access/project-form.store';
import { FakeEventSources } from '../../testing/fake-event-source.testing';
import { clarifiedRun } from '../../testing/clarification.testing';
import { RUN_ID, blueprint, planningRun } from '../../testing/planning.testing';
import {
  PROJECT_ID,
  detail,
  document as makeDocument,
  rules,
} from '../../testing/projects.testing';
import { ProjectFramePageComponent } from './project-frame-page.component';

@Component({
  template: '<h2 #heading tabindex="-1">A tab</h2>',
})
class StubTabPage {
  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');

  focusHeading(): void {
    this.heading().nativeElement.focus();
  }
}

const PROJECT_URL = `/api/projects/${PROJECT_ID}`;
const RULES_URL = '/api/projects/rules';
const RUNS_URL = `${PROJECT_URL}/planning-runs`;
const SERVER_ERROR = { status: 500, statusText: 'Error' };
const NOT_FOUND = { status: 404, statusText: 'Not Found' };
const PLAN_LATEST_URL = `${PROJECT_URL}/plan-versions/latest`;

describe('ProjectFramePageComponent', () => {
  let http: HttpTestingController;
  let harness: RouterTestingHarness;
  let frame: ProjectFramePageComponent;
  let sources: FakeEventSources;

  beforeEach(async () => {
    sources = new FakeEventSources();
    TestBed.configureTestingModule({
      providers: [
        ProjectFormStore,
        DocumentAnnouncer,
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: EVENT_SOURCE_FACTORY, useValue: sources.factory },
        provideRouter(
          [
            {
              path: 'projects/:projectId',
              component: ProjectFramePageComponent,
              children: [
                { path: 'documents', component: StubTabPage },
                { path: 'blueprint', component: StubTabPage },
                { path: 'plan', component: StubTabPage },
              ],
            },
          ],
          withComponentInputBinding(),
          withRouterConfig({ paramsInheritanceStrategy: 'always' }),
        ),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    harness = await RouterTestingHarness.create();
  });

  afterEach(() => {
    http.verify();
    document.body.replaceChildren();
  });

  async function settle(): Promise<void> {
    for (let hop = 0; hop < 10; hop++) {
      await Promise.resolve();
    }
    await harness.fixture.whenStable();
  }

  async function open(
    options: { run?: ReturnType<typeof planningRun> | null; tab?: string } = {},
  ): Promise<void> {
    const { run = null, tab = 'documents' } = options;
    frame = await harness.navigateByUrl(
      `/projects/${PROJECT_ID}/${tab}`,
      ProjectFramePageComponent,
    );
    harness.fixture.detectChanges();
    http.expectOne(PROJECT_URL).flush(detail([makeDocument()]));
    http.expectOne(RULES_URL).flush(rules);
    const latest = http.expectOne(`${RUNS_URL}/latest`);
    if (run === null) {
      latest.flush(null, NOT_FOUND);
    } else {
      latest.flush(run);
    }
    await settle();
  }

  function root(): HTMLElement {
    return harness.routeNativeElement ?? document.body;
  }

  function tabLinks(): HTMLAnchorElement[] {
    return Array.from(root().querySelectorAll('rm-route-tabs a'));
  }

  async function switchTo(tab: string): Promise<void> {
    await harness.navigateByUrl(`/projects/${PROJECT_ID}/${tab}`);
    await settle();
  }

  function button(label: string): HTMLButtonElement {
    const match = Array.from(root().querySelectorAll('button')).find(
      (candidate) =>
        candidate.textContent.trim() === label || candidate.getAttribute('aria-label') === label,
    );
    if (match === undefined) {
      throw new Error(`No button "${label}".`);
    }
    return match;
  }

  async function startDeepLink(): Promise<void> {
    frame = await harness.navigateByUrl(
      `/projects/${PROJECT_ID}/documents`,
      ProjectFramePageComponent,
    );
    harness.fixture.detectChanges();
  }

  it('shows a loading state while the project loads, and the live region is the same afterwards', async () => {
    frame = await harness.navigateByUrl(
      `/projects/${PROJECT_ID}/documents`,
      ProjectFramePageComponent,
    );
    harness.fixture.detectChanges();
    const region = requireElement(root(), '[role="status"]', HTMLElement);

    expect(region.textContent).toContain('Loading the project…');

    http.expectOne(PROJECT_URL).flush(detail());
    http.expectOne(RULES_URL).flush(rules);
    http.expectOne(`${RUNS_URL}/latest`).flush(null, NOT_FOUND);
    await settle();

    expect(requireElement(root(), '[role="status"]', HTMLElement)).toBe(region);
  });

  it('shows the project name, the three tabs and the open tab', async () => {
    await open({ tab: 'blueprint' });

    expect(requireElement(root(), 'h1', HTMLElement).textContent).toContain('Payments revamp');
    expect(tabLinks().map((link) => link.textContent.trim().split(/\s+/).at(0))).toEqual([
      'Documents',
      'Blueprint',
      'Plan',
    ]);
    expect(tabLinks().map((link) => link.getAttribute('aria-current'))).toEqual([
      null,
      'page',
      null,
    ]);
    expect(requireElement(root(), 'h2', HTMLElement).textContent).toBe('A tab');
  });

  it('counts the documents beside the Documents tab', async () => {
    await open();

    expect(tabLinks().at(0)?.querySelector('.note-text')?.textContent).toBe('1');
  });

  describe('the Blueprint tab note', () => {
    it('has no note when the project has no run', async () => {
      await open();

      expect(tabLinks().at(1)?.querySelector('.note')).toBeNull();
    });

    it('asks for review when the blueprint waits for it', async () => {
      const run = planningRun({ status: 'AwaitingBlueprintReview' });
      await open({ run });
      http.expectOne(`${RUNS_URL}/${RUN_ID}/blueprint`).flush(blueprint());
      await settle();

      expect(tabLinks().at(1)?.querySelector('.note-text')?.textContent).toBe('Needs review');
    });

    it('says planning is running', async () => {
      await open({ run: planningRun({ status: 'Running' }) });
      expect(tabLinks().at(1)?.querySelector('.note-text')?.textContent).toBe('Planning…');
    });

    it('says the documents need detail on the Documents tab, in text', async () => {
      await open({ run: clarifiedRun() });
      expect(tabLinks().at(0)?.querySelector('.note-text')?.textContent).toBe('Needs detail');
    });

    it('says planning failed', async () => {
      await open({ run: planningRun({ status: 'Failed' }) });
      expect(tabLinks().at(1)?.querySelector('.note-text')?.textContent).toBe('Failed');
    });
  });

  describe('the browser title', () => {
    it('names the tab, the project and the app', async () => {
      await open();

      expect(TestBed.inject(Title).getTitle()).toBe('Documents · Payments revamp · ReqMapper');
    });

    it('follows the tab', async () => {
      await open();

      await switchTo('plan');

      expect(TestBed.inject(Title).getTitle()).toBe('Plan · Payments revamp · ReqMapper');
    });
  });

  describe('switching tabs', () => {
    it('keeps the stores of the project, and the rows in them', async () => {
      await open();
      const rows = harness.routeDebugElement?.injector.get(DocumentRowsStore);
      rows?.append(uploadingRow('u1', 'big.txt', 10));

      await switchTo('blueprint');

      expect(harness.routeDebugElement?.injector.get(DocumentRowsStore)).toBe(rows);
      expect(rows?.rows().map((row) => row.fileName)).toContain('big.txt');
      http.expectNone(PROJECT_URL);
    });

    it('moves focus to the new tab heading, but not on arrival', async () => {
      await open();
      expect(document.activeElement).not.toBe(root().querySelector('h2'));

      await switchTo('blueprint');
      await settle();

      expect(document.activeElement).toBe(root().querySelector('h2'));
    });
  });

  describe('the limits of the API', () => {
    it('loads them on a deep link and does not ask again when the list already did', async () => {
      const loadingRules = TestBed.inject(ProjectFormStore).loadRules();
      http.expectOne(RULES_URL).flush(rules);
      await loadingRules;
      await startDeepLink();

      http.expectOne(PROJECT_URL).flush(detail());
      http.expectOne(`${RUNS_URL}/latest`).flush(null, NOT_FOUND);
      await settle();

      expect(requireElement(root(), 'h1', HTMLElement).textContent).toContain('Payments revamp');
      http.expectNone(RULES_URL);
    });

    it('makes the page wait for them', async () => {
      await startDeepLink();

      http.expectOne(PROJECT_URL).flush(detail());
      http.expectOne(`${RUNS_URL}/latest`).flush(null, NOT_FOUND);
      await settle();

      expect(root().textContent).toContain('Loading the project…');
      expect(root().querySelector('rm-route-tabs')).toBeNull();
      http.expectOne(RULES_URL).flush(rules);
    });

    it('shows the load error when they cannot be loaded', async () => {
      await startDeepLink();
      http.expectOne(PROJECT_URL).flush(detail());
      http.expectOne(RULES_URL).flush(null, SERVER_ERROR);
      http.expectOne(`${RUNS_URL}/latest`).flush(null, NOT_FOUND);
      await settle();

      expect(root().textContent).toContain('Could not load this project');
      expect(root().querySelector('rm-route-tabs')).toBeNull();
    });
  });

  describe('the status region', () => {
    function liveRegion(): HTMLElement {
      return requireElement(root(), '.visually-hidden[role="status"]', HTMLElement);
    }

    it('speaks every message but floats only successes as a toast', async () => {
      await open();
      const announcer = TestBed.inject(DocumentAnnouncer);

      announcer.announce('Created Payments revamp. Add its requirements below.', 'success');
      announcer.announce('scope.md failed: Not UTF-8.');
      await settle();

      expect(liveRegion().textContent).toContain('scope.md failed: Not UTF-8.');
      expect(liveRegion().textContent).toContain('Created Payments revamp.');
      const shown = TestBed.inject(ToastService).toast()?.text ?? '';
      expect(shown).toContain('Created Payments revamp.');
      expect(shown).not.toContain('failed');
    });

    it('shows no toast for a failure alone', async () => {
      await open();

      TestBed.inject(DocumentAnnouncer).announce('Live progress lost for scope.md.');
      await settle();

      expect(liveRegion().textContent).toContain('Live progress lost for scope.md.');
      expect(TestBed.inject(ToastService).toast()).toBeNull();
    });
  });

  describe('editing the project', () => {
    it('saves the new name and shows it as the heading', async () => {
      await open();
      button('Edit project Payments revamp').click();
      await settle();

      Array.from(root().querySelectorAll<HTMLButtonElement>('footer button'))
        .find((candidate) => candidate.textContent.trim() === 'Save')
        ?.click();
      const request = http.expectOne(PROJECT_URL);
      expect(request.request.method).toBe('PUT');
      request.flush(detail([], { name: 'Renamed' }));
      await settle();

      expect(requireElement(root(), 'h1', HTMLHeadingElement).textContent).toBe('Renamed');
      expect(root().querySelector('rm-project-form')).toBeNull();
    });
  });

  describe('after an approval made on this visit', () => {
    async function approveHere(): Promise<void> {
      await open({ run: planningRun({ status: 'AwaitingBlueprintReview' }) });
      http.expectOne(`${RUNS_URL}/${RUN_ID}/blueprint`).flush(blueprint());
      await settle();
      const approving = harness.routeDebugElement?.injector.get(BlueprintReviewStore).approve();
      http
        .expectOne(`${RUNS_URL}/${RUN_ID}/blueprint-decision`)
        .flush({ runId: RUN_ID }, { status: 202, statusText: 'Accepted' });
      await vi.waitFor(() => {
        http
          .expectOne(`${RUNS_URL}/${RUN_ID}`)
          .flush(planningRun({ status: 'Running', stage: 'ApplyingDecision' }));
      });
      await approving;
      await vi.waitFor(() => {
        expect(sources.opened.length).toBeGreaterThan(0);
      });
    }

    it('shows the plan once it is ready, even when another tab is open', async () => {
      await approveHere();

      sources.last().emitRaw(JSON.stringify(planningRun({ status: 'PlanReady' })));
      await settle();

      expect(TestBed.inject(Router).url).toBe(`/projects/${PROJECT_ID}/plan`);
      for (const request of http.match(PLAN_LATEST_URL)) {
        request.flush(null, NOT_FOUND);
      }
      for (const request of http.match(`${RUNS_URL}/${RUN_ID}/blueprint`)) {
        request.flush(blueprint());
      }
    });

    it('stays on the tab when the plan was already ready on arrival', async () => {
      await open({ run: planningRun({ status: 'PlanReady' }) });
      for (const request of http.match(PLAN_LATEST_URL)) {
        request.flush(null, NOT_FOUND);
      }
      for (const request of http.match(`${RUNS_URL}/${RUN_ID}/blueprint`)) {
        request.flush(blueprint());
      }
      await settle();

      expect(TestBed.inject(Router).url).toBe(`/projects/${PROJECT_ID}/documents`);
    });
  });

  describe('when the project cannot be shown', () => {
    it('says the project no longer exists on a 404', async () => {
      frame = await harness.navigateByUrl(
        `/projects/${PROJECT_ID}/documents`,
        ProjectFramePageComponent,
      );
      harness.fixture.detectChanges();
      http.expectOne(PROJECT_URL).flush(null, NOT_FOUND);
      http.expectOne(RULES_URL).flush(rules);
      http.expectOne(`${RUNS_URL}/latest`).flush(null, NOT_FOUND);
      await settle();

      expect(requireElement(root(), 'h1', HTMLElement).textContent.trim()).toBe(
        'This project no longer exists',
      );
      expect(root().querySelector('rm-route-tabs')).toBeNull();
    });

    it('explains a failed load and loads again on Try again', async () => {
      frame = await harness.navigateByUrl(
        `/projects/${PROJECT_ID}/documents`,
        ProjectFramePageComponent,
      );
      harness.fixture.detectChanges();
      http.expectOne(PROJECT_URL).flush(null, SERVER_ERROR);
      http.expectOne(RULES_URL).flush(rules);
      http.expectOne(`${RUNS_URL}/latest`).flush(null, NOT_FOUND);
      await settle();
      expect(root().textContent).toContain('Could not load this project');

      Array.from(root().querySelectorAll('button'))
        .find((candidate) => candidate.textContent.trim() === 'Try again')
        ?.click();
      await settle();

      http.expectOne(PROJECT_URL).flush(detail());
      for (const request of http.match(RULES_URL)) {
        request.flush(rules);
      }
      http.expectOne(`${RUNS_URL}/latest`).flush(null, NOT_FOUND);
      await settle();
      expect(requireElement(root(), 'h1', HTMLElement).textContent).toContain('Payments revamp');
    });
  });

  describe('leaving the project', () => {
    function dialogButton(label: string): HTMLButtonElement {
      const match = Array.from(root().querySelectorAll<HTMLButtonElement>('footer button')).find(
        (candidate) => candidate.textContent.trim() === label,
      );
      if (match === undefined) {
        throw new Error(`No dialog button "${label}".`);
      }
      return match;
    }

    it('lets the person go when nothing is uploading', async () => {
      await open();

      expect(frame.canLeave()).toBe(true);
    });

    it('asks first while a file is uploading, and stays on Stay', async () => {
      await open();
      harness.routeDebugElement?.injector
        .get(DocumentRowsStore)
        .append(uploadingRow('u1', 'big.txt', 10));
      await settle();

      const decision = frame.canLeave();
      await settle();
      expect(root().textContent).toContain('Stop uploading?');
      dialogButton('Stay').click();

      expect(await decision).toBe(false);
    });

    it('leaves on Leave and stop uploads', async () => {
      await open();
      harness.routeDebugElement?.injector
        .get(DocumentRowsStore)
        .append(uploadingRow('u1', 'big.txt', 10));
      await settle();

      const decision = frame.canLeave();
      await settle();
      dialogButton('Leave and stop uploads').click();

      expect(await decision).toBe(true);
    });

    it('empties the shared announcer when the project is left', async () => {
      await open();
      const announcer = TestBed.inject(DocumentAnnouncer);
      announcer.announce('Created Payments revamp.');

      harness.fixture.destroy();

      expect(announcer.message()).toBe('');
    });
  });
});
