import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { DocumentAnnouncer } from '../../data-access/document-announcer.store';
import { EVENT_SOURCE_FACTORY } from '../../data-access/document-events.service';
import { PlanChartViewsStore } from '../../data-access/plan-chart-views.store';
import { PlanCommentaryStore } from '../../data-access/plan-commentary.store';
import { PlanRisksStore } from '../../data-access/plan-risks.store';
import { PlanSelectionStore } from '../../data-access/plan-selection.store';
import { PlanTreeStore } from '../../data-access/plan-tree.store';
import { PlanVersionsStore } from '../../data-access/plan-versions.store';
import { PlanStore } from '../../data-access/plan.store';
import { PlanningRunStore } from '../../data-access/planning-run.store';
import { PlanningScopeStore } from '../../data-access/planning-scope.store';
import { WhatIfStore } from '../../data-access/what-if.store';
import { FakeEventSources } from '../../testing/fake-event-source.testing';
import { OLDER_VERSION_ID, versionList } from '../../testing/plan-version.testing';
import { planVersion, planningRun } from '../../testing/planning.testing';
import { PROJECT_ID } from '../../testing/projects.testing';
import { PlanTabPageComponent } from './plan-tab-page.component';

const BASE = `/api/projects/${PROJECT_ID}`;
const VERSIONS_URL = `${BASE}/plan-versions`;

describe('PlanTabPageComponent, Rebalance chat', () => {
  let http: HttpTestingController;
  let router: Router;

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
    router = TestBed.inject(Router);
    router.setUpLocationChangeListener();
  });

  afterEach(() => {
    http.match(
      (request) =>
        request.method === 'POST' &&
        (request.url.endsWith('/commentary') || request.url.endsWith('/risk-review')),
    );
    http.verify();
    document.body.replaceChildren();
  });

  async function settle(): Promise<void> {
    for (let hop = 0; hop < 10; hop++) {
      await Promise.resolve();
    }
  }

  async function openPage(url = '/'): Promise<ComponentFixture<PlanTabPageComponent>> {
    const planning = TestBed.inject(PlanningRunStore);
    const loadingRun = planning.loadLatest(PROJECT_ID);
    http
      .expectOne(`${BASE}/planning-runs/latest`)
      .flush(planningRun({ status: 'PlanReady', stage: 'AllocatingCapacity' }));
    await loadingRun;
    const plan = TestBed.inject(PlanStore);
    const loadingPlan = plan.loadLatest(PROJECT_ID);
    http.expectOne(`${VERSIONS_URL}/latest`).flush(planVersion({ number: 3 }));
    await loadingPlan;
    await router.navigateByUrl(url);
    const fixture = TestBed.createComponent(PlanTabPageComponent);
    fixture.componentRef.setInput('projectId', PROJECT_ID);
    document.body.append(fixture.nativeElement as HTMLElement);
    await fixture.whenStable();
    return fixture;
  }

  it('opens the Rebalance chat from the Rebalance button on the current version', async () => {
    const fixture = await openPage();
    const root = fixture.nativeElement as HTMLElement;

    requireElement(root, '[data-what-if-button]', HTMLButtonElement).click();
    await fixture.whenStable();

    const dialog = requireElement(root, 'rm-what-if-dialog dialog', HTMLDialogElement);
    expect(dialog.open).toBe(true);
    expect(dialog.textContent).toContain('No changes yet. Describe one below.');
  });

  it('offers no Rebalance button on an older, read-only version', async () => {
    const fixture = await openPage(`/?version=${OLDER_VERSION_ID}`);
    http.expectOne(VERSIONS_URL).flush(versionList());
    http
      .expectOne(`${VERSIONS_URL}/${OLDER_VERSION_ID}`)
      .flush(planVersion({ versionId: OLDER_VERSION_ID, number: 1, isCurrent: false }));
    await settle();
    await fixture.whenStable();

    expect(
      (fixture.nativeElement as HTMLElement).querySelector('[data-what-if-button]'),
    ).toBeNull();
  });
});
