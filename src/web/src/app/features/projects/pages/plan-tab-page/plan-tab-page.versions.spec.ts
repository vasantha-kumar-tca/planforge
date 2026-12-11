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
import { WhatIfStore } from '../../data-access/what-if.store';
import { PlanTreeStore } from '../../data-access/plan-tree.store';
import { PlanVersionsStore } from '../../data-access/plan-versions.store';
import { PlanStore } from '../../data-access/plan.store';
import { PlanningRunStore } from '../../data-access/planning-run.store';
import { PlanningScopeStore } from '../../data-access/planning-scope.store';
import { FakeEventSources } from '../../testing/fake-event-source.testing';
import { OLDER_VERSION_ID, versionList } from '../../testing/plan-version.testing';
import { VERSION_ID, planVersion, planningRun } from '../../testing/planning.testing';
import { PROJECT_ID } from '../../testing/projects.testing';
import { PlanTabPageComponent } from './plan-tab-page.component';

const BASE = `/api/projects/${PROJECT_ID}`;
const LATEST_RUN_URL = `${BASE}/planning-runs/latest`;
const VERSIONS_URL = `${BASE}/plan-versions`;
const LATEST_PLAN_URL = `${VERSIONS_URL}/latest`;
const OLDER_URL = `${VERSIONS_URL}/${OLDER_VERSION_ID}`;
const RESTORE_URL = `${OLDER_URL}/restore`;

describe('PlanTabPageComponent, plan versions', () => {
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
    // The page asks for explanations of the current version; these tests do not look at them.
    http.match(
      (request) =>
        request.method === 'POST' &&
        (request.url.endsWith('/commentary') || request.url.endsWith('/risk-review')),
    );
    http.verify();
    document.body.replaceChildren();
  });

  /** The router answers on a later task than the promises settle() flushes. */
  async function routerTurn(): Promise<void> {
    await new Promise<void>((resolve) => {
      setTimeout(resolve);
    });
    await settle();
  }

  async function settle(): Promise<void> {
    for (let hop = 0; hop < 10; hop++) {
      await Promise.resolve();
    }
  }

  async function openPage(url = '/'): Promise<ComponentFixture<PlanTabPageComponent>> {
    const planning = TestBed.inject(PlanningRunStore);
    const loadingRun = planning.loadLatest(PROJECT_ID);
    http
      .expectOne(LATEST_RUN_URL)
      .flush(planningRun({ status: 'PlanReady', stage: 'AllocatingCapacity' }));
    await loadingRun;
    const plan = TestBed.inject(PlanStore);
    const loadingPlan = plan.loadLatest(PROJECT_ID);
    http.expectOne(LATEST_PLAN_URL).flush(planVersion({ number: 3 }));
    await loadingPlan;
    await router.navigateByUrl(url);
    const fixture = TestBed.createComponent(PlanTabPageComponent);
    fixture.componentRef.setInput('projectId', PROJECT_ID);
    document.body.append(fixture.nativeElement as HTMLElement);
    await fixture.whenStable();
    return fixture;
  }

  function root(fixture: ComponentFixture<unknown>): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function buttonLabelled(
    fixture: ComponentFixture<unknown>,
    label: string,
  ): HTMLButtonElement | null {
    return (
      Array.from(root(fixture).querySelectorAll('button')).find(
        (candidate) => candidate.textContent.trim() === label,
      ) ?? null
    );
  }

  async function openOlder(): Promise<ComponentFixture<PlanTabPageComponent>> {
    const fixture = await openPage(`/?version=${OLDER_VERSION_ID}`);
    http.expectOne(VERSIONS_URL).flush(versionList());
    http
      .expectOne(OLDER_URL)
      .flush(planVersion({ versionId: OLDER_VERSION_ID, number: 1, isCurrent: false }));
    await settle();
    await fixture.whenStable();
    return fixture;
  }

  it('tells which version is on screen and opens the list from the Versions button', async () => {
    const fixture = await openPage();
    expect(root(fixture).querySelector('.version-label')?.textContent.trim()).toBe('Version 3');
    expect(root(fixture).querySelector('.version-tag')?.textContent.trim()).toBe('Current');

    requireElement(root(fixture), '[data-versions-button]', HTMLButtonElement).click();
    http.expectOne(VERSIONS_URL).flush(versionList());
    await settle();
    await fixture.whenStable();

    const dialog = requireElement(
      root(fixture),
      'rm-plan-versions-dialog dialog',
      HTMLDialogElement,
    );
    expect(dialog.open).toBe(true);
    expect(dialog.querySelectorAll('tbody tr')).toHaveLength(3);
  });

  it('opens an older version from the versions list, read-only', async () => {
    const fixture = await openPage();
    requireElement(root(fixture), '[data-versions-button]', HTMLButtonElement).click();
    http.expectOne(VERSIONS_URL).flush(versionList());
    await settle();
    await fixture.whenStable();

    requireElement(root(fixture), '[aria-label="View Version 1"]', HTMLButtonElement).click();
    await routerTurn();
    http.match(VERSIONS_URL).forEach((pending) => {
      pending.flush(versionList());
    });
    http
      .expectOne(OLDER_URL)
      .flush(planVersion({ versionId: OLDER_VERSION_ID, number: 1, isCurrent: false }));
    await settle();
    await fixture.whenStable();

    expect(router.url).toContain(`version=${OLDER_VERSION_ID}`);
    expect(root(fixture).querySelector('rm-read-only-version-banner')).not.toBeNull();
  });

  describe('an older version in the address', () => {
    it('shows the banner and the older plan, read-only', async () => {
      const fixture = await openOlder();

      expect(root(fixture).querySelector('rm-read-only-version-banner')?.textContent).toContain(
        'You are viewing version 1 of 3. It is read-only.',
      );
      expect(root(fixture).querySelector('.version-label')?.textContent.trim()).toBe('Version 1');
      expect(root(fixture).querySelector('.version-tag')?.textContent.trim()).toBe('Read-only');
      expect(root(fixture).querySelector('[data-edit]')).toBeNull();
    });

    it('offers neither Start new run nor the plan actions', async () => {
      const fixture = await openOlder();

      expect(buttonLabelled(fixture, 'Start new run')).toBeNull();
      expect(root(fixture).querySelector('[aria-label="Plan actions"]')).toBeNull();
      expect(root(fixture).querySelector('rm-allocation-commentary')).toBeNull();
    });

    it('sends no commentary or risk review request for it', async () => {
      await openOlder();

      http.expectNone(`${OLDER_URL}/commentary`);
      http.expectNone(`${OLDER_URL}/risk-review`);
    });

    it('says the version does not exist when the project has no such version', async () => {
      const fixture = await openPage(`/?version=${OLDER_VERSION_ID}`);
      http.expectOne(VERSIONS_URL).flush(versionList());
      http.expectOne(OLDER_URL).flush(null, { status: 404, statusText: 'Not Found' });
      await settle();
      await fixture.whenStable();

      expect(root(fixture).textContent).toContain('This version does not exist in this project.');
      expect(buttonLabelled(fixture, 'Back to current version')).not.toBeNull();
    });

    it('goes back to the current version, dropping the address parameter', async () => {
      const fixture = await openOlder();

      buttonLabelled(fixture, 'Back to current version')?.click();
      await routerTurn();
      http.expectOne(LATEST_PLAN_URL).flush(planVersion({ number: 3 }));
      await settle();
      await fixture.whenStable();

      expect(router.url).not.toContain('version=');
      expect(root(fixture).querySelector('rm-read-only-version-banner')).toBeNull();
      expect(buttonLabelled(fixture, 'Start new run')).not.toBeNull();
    });

    it('restores it after a question, which makes a new current version', async () => {
      const fixture = await openOlder();

      buttonLabelled(fixture, 'Restore this version')?.click();
      await fixture.whenStable();
      expect(root(fixture).querySelector('rm-confirm-dialog')?.textContent).toContain(
        'Restore version 1?',
      );
      const confirm = Array.from(
        root(fixture).querySelectorAll<HTMLButtonElement>('rm-confirm-dialog button'),
      ).find((candidate) => candidate.textContent.trim() === 'Restore');
      confirm?.click();
      await settle();
      const request = http.expectOne(RESTORE_URL);
      expect(request.request.body).toEqual({ currentVersionId: VERSION_ID });
      request.flush(planVersion({ versionId: 'v4', number: 4 }), {
        status: 201,
        statusText: 'Created',
      });
      await settle();
      http.match(VERSIONS_URL).forEach((pending) => {
        pending.flush(versionList());
      });
      await settle();
      await fixture.whenStable();

      expect(router.url).not.toContain('version=');
      expect(root(fixture).querySelector('.version-label')?.textContent.trim()).toBe('Version 4');
      expect(root(fixture).querySelector('.version-tag')?.textContent.trim()).toBe('Current');
      expect(root(fixture).querySelector('rm-read-only-version-banner')).toBeNull();
      expect(document.activeElement).toBe(
        requireElement(root(fixture), '[data-versions-button]', HTMLButtonElement),
      );
    });

    it('offers Reload when the plan moved on, and reads the list again', async () => {
      const fixture = await openOlder();
      buttonLabelled(fixture, 'Restore this version')?.click();
      await fixture.whenStable();
      Array.from(root(fixture).querySelectorAll<HTMLButtonElement>('rm-confirm-dialog button'))
        .find((candidate) => candidate.textContent.trim() === 'Restore')
        ?.click();
      await settle();
      http
        .expectOne(RESTORE_URL)
        .flush({ title: 'Stale', status: 409 }, { status: 409, statusText: 'Conflict' });
      await settle();
      await fixture.whenStable();

      const reload = requireElement(
        root(fixture),
        'rm-confirm-dialog [data-error-action]',
        HTMLButtonElement,
      );
      expect(reload.textContent.trim()).toBe('Reload');
      reload.click();
      await settle();

      http.expectOne(VERSIONS_URL).flush(versionList());
    });

    it('shows no Reload when the restore failed for another reason', async () => {
      const fixture = await openOlder();
      buttonLabelled(fixture, 'Restore this version')?.click();
      await fixture.whenStable();
      Array.from(root(fixture).querySelectorAll<HTMLButtonElement>('rm-confirm-dialog button'))
        .find((candidate) => candidate.textContent.trim() === 'Restore')
        ?.click();
      await settle();
      http
        .expectOne(RESTORE_URL)
        .flush({ title: 'Boom', status: 500 }, { status: 500, statusText: 'Server Error' });
      await settle();
      await fixture.whenStable();

      expect(root(fixture).querySelector('rm-confirm-dialog [data-error-action]')).toBeNull();
    });

    it('says explanations are written for the current version when none are stored', async () => {
      const fixture = await openOlder();

      expect(root(fixture).querySelector('.note')?.textContent.trim()).toBe(
        'Explanations are written for the current version.',
      );
    });
  });
});
