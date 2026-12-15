import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { FileDownload } from '../../../../core/files/file-download';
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
import { VERSION_ID, planVersion, planningRun } from '../../testing/planning.testing';
import { PROJECT_ID } from '../../testing/projects.testing';
import { PlanTabPageComponent } from './plan-tab-page.component';
import { DECK_FALLBACK_NOTICE } from './deck-export-flow';

const BASE = `/api/projects/${PROJECT_ID}`;
const DECK_URL = `${BASE}/plan-versions/${VERSION_ID}/deck`;

describe('PlanTabPageComponent, deck export', () => {
  const save = vi.fn<(blob: Blob, fileName: string) => void>();
  let http: HttpTestingController;

  beforeEach(() => {
    save.mockReset();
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
        { provide: FileDownload, useValue: { save } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    TestBed.inject(Router).setUpLocationChangeListener();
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

  async function open(withPlan: boolean): Promise<ComponentFixture<PlanTabPageComponent>> {
    const planning = TestBed.inject(PlanningRunStore);
    const loadingRun = planning.loadLatest(PROJECT_ID);
    const run = http.expectOne(`${BASE}/planning-runs/latest`);
    if (withPlan) {
      run.flush(planningRun({ status: 'PlanReady', stage: 'AllocatingCapacity' }));
    } else {
      run.flush(null, { status: 404, statusText: 'Not Found' });
    }
    await loadingRun;
    if (withPlan) {
      const loadingPlan = TestBed.inject(PlanStore).loadLatest(PROJECT_ID);
      http.expectOne(`${BASE}/plan-versions/latest`).flush(planVersion({ number: 3 }));
      await loadingPlan;
    }
    const fixture = TestBed.createComponent(PlanTabPageComponent);
    fixture.componentRef.setInput('projectId', PROJECT_ID);
    document.body.append(fixture.nativeElement as HTMLElement);
    await fixture.whenStable();
    return fixture;
  }

  function root(fixture: ComponentFixture<unknown>): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function trigger(fixture: ComponentFixture<unknown>): HTMLButtonElement {
    return requireElement(
      root(fixture),
      'rm-overflow-menu button[aria-haspopup]',
      HTMLButtonElement,
    );
  }

  async function pick(fixture: ComponentFixture<unknown>, label: string): Promise<void> {
    trigger(fixture).click();
    await fixture.whenStable();
    const item = Array.from(
      root(fixture).querySelectorAll<HTMLButtonElement>('[role="menuitem"]'),
    ).find((candidate) => candidate.textContent.trim() === label);
    item?.click();
    await fixture.whenStable();
  }

  it('offers the Export deck menu with both decks in the version row', async () => {
    const fixture = await open(true);

    expect(trigger(fixture).textContent).toContain('Export deck');
    expect(trigger(fixture).getAttribute('aria-disabled')).toBeNull();
    trigger(fixture).click();
    await fixture.whenStable();
    const items = Array.from(root(fixture).querySelectorAll('[role="menuitem"]')).map((item) =>
      item.textContent.trim(),
    );
    expect(items).toEqual(['Executive deck', 'Technical deck']);
  });

  it('requests the executive deck, shows busy text, then saves the file', async () => {
    const fixture = await open(true);

    await pick(fixture, 'Executive deck');
    const request = http.expectOne((candidate) => candidate.url === DECK_URL);
    expect(request.request.params.get('tone')).toBe('executive');
    expect(trigger(fixture).textContent).toContain('Exporting deck…');
    expect(trigger(fixture).getAttribute('aria-disabled')).toBe('true');

    request.flush(new Blob(['x']), {
      headers: { 'Content-Disposition': 'attachment; filename="atlas-v3-executive.pptx"' },
    });
    await settle();
    await fixture.whenStable();

    expect(save).toHaveBeenCalledWith(expect.any(Blob), 'atlas-v3-executive.pptx');
    expect(trigger(fixture).textContent).toContain('Export deck');
    expect(root(fixture).querySelector('[role="alert"]')).toBeNull();
  });

  it('shows the fixed-wording notice and announces it once for the fallback narrative', async () => {
    const fixture = await open(true);

    await pick(fixture, 'Technical deck');
    http
      .expectOne((candidate) => candidate.url === DECK_URL)
      .flush(new Blob(['x']), {
        headers: {
          'Content-Disposition': 'attachment; filename="atlas-v3-technical.pptx"',
          'ReqMapper-Deck-Narrative': 'Fallback',
        },
      });
    await settle();
    await fixture.whenStable();

    const notice = requireElement(root(fixture), '.notice', HTMLElement);
    expect(notice.textContent).toContain('standard wording');
    expect(root(fixture).querySelector('.notice[role="status"]')).toBeNull();
    const announced = TestBed.inject(DocumentAnnouncer).message();
    expect(announced).toContain('Deck downloaded: atlas-v3-technical.pptx.');
    expect(announced).toContain(DECK_FALLBACK_NOTICE);
    expect(root(fixture).querySelector('[role="alert"]')).toBeNull();
  });

  it('shows the error in the alert slot and keeps the trigger usable', async () => {
    const fixture = await open(true);

    await pick(fixture, 'Executive deck');
    http
      .expectOne((candidate) => candidate.url === DECK_URL)
      .flush(null, { status: 503, statusText: 'Unavailable' });
    await settle();
    await fixture.whenStable();

    expect(requireElement(root(fixture), '[role="alert"]', HTMLElement).textContent).toContain(
      'Deck export is not available on this server.',
    );
    expect(trigger(fixture).getAttribute('aria-disabled')).toBeNull();
  });

  it('does not show Export deck or a hint when there is no plan yet', async () => {
    const fixture = await open(false);

    expect(root(fixture).textContent).toContain('No plan yet');
    expect(root(fixture).querySelector('rm-overflow-menu')).toBeNull();
    expect(root(fixture).textContent).not.toContain('Export');
  });

  it('does not show Export deck while the plan is being built', async () => {
    const planning = TestBed.inject(PlanningRunStore);
    const loadingRun = planning.loadLatest(PROJECT_ID);
    http
      .expectOne(`${BASE}/planning-runs/latest`)
      .flush(planningRun({ status: 'Running', stage: 'AllocatingCapacity' }));
    await loadingRun;
    const fixture = TestBed.createComponent(PlanTabPageComponent);
    fixture.componentRef.setInput('projectId', PROJECT_ID);
    document.body.append(fixture.nativeElement as HTMLElement);
    await fixture.whenStable();

    expect(root(fixture).textContent).toContain('Building the plan…');
    expect(root(fixture).querySelector('rm-overflow-menu')).toBeNull();
  });
});
