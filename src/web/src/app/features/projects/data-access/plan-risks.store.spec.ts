import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { type PlanRisks } from '../models/risk.model';
import { planVersion, VERSION_ID } from '../testing/planning.testing';
import { PROJECT_ID } from '../testing/projects.testing';
import { noRisks, notRequestedRisks, readyRisks } from '../testing/risk.testing';
import { DocumentAnnouncer } from './document-announcer.store';
import {
  RISKS_READY_ANNOUNCEMENT,
  RISKS_UNAVAILABLE_ANNOUNCEMENT,
  RISKS_WRITING_ANNOUNCEMENT,
} from './plan-messages';
import { PlanRisksStore } from './plan-risks.store';
import { PlanStore } from './plan.store';

const VERSIONS_URL = `/api/projects/${PROJECT_ID}/plan-versions`;
const LATEST_URL = `${VERSIONS_URL}/latest`;
const REVIEW_URL = `${VERSIONS_URL}/${VERSION_ID}/risk-review`;

describe('PlanRisksStore', () => {
  let store: PlanRisksStore;
  let plan: PlanStore;
  let http: HttpTestingController;
  let announcer: DocumentAnnouncer;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        PlanStore,
        PlanRisksStore,
        DocumentAnnouncer,
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    store = TestBed.inject(PlanRisksStore);
    plan = TestBed.inject(PlanStore);
    http = TestBed.inject(HttpTestingController);
    announcer = TestBed.inject(DocumentAnnouncer);
  });

  afterEach(() => {
    http.verify();
  });

  async function loaded(risks: PlanRisks = notRequestedRisks()): Promise<void> {
    const loading = plan.loadLatest(PROJECT_ID);
    http.expectOne(LATEST_URL).flush(planVersion({ risks }));
    await loading;
  }

  function failWith(code: string, status: number): void {
    http
      .expectOne(REVIEW_URL)
      .flush({ title: 'Failed', status, code }, { status, statusText: 'Failed' });
  }

  it('shows nothing before a plan is loaded', () => {
    expect(store.risks()).toBeNull();
    expect(store.viewState()).toBe('loading');
    expect(store.total()).toBe(0);
  });

  it('shows the findings of the version at once and waits for the explanations', async () => {
    await loaded();

    expect(store.risks()?.unassignable).toHaveLength(2);
    expect(store.viewState()).toBe('loading');
    expect(store.total()).toBe(5);
  });

  it('asks once for the explanations of a version and shows the answer', async () => {
    await loaded();

    const asking = store.requestForVersionOnScreen(PROJECT_ID);
    http.expectOne(REVIEW_URL).flush(readyRisks());
    await asking;
    await store.requestForVersionOnScreen(PROJECT_ID);

    expect(store.viewState()).toBe('ready');
    expect(store.risks()?.unassignable[0].recommendation).toBe('Hire');
    expect(announcer.message()).toContain(RISKS_READY_ANNOUNCEMENT);
  });

  it('announces that explanations are being written', async () => {
    await loaded();

    const asking = store.requestForVersionOnScreen(PROJECT_ID);

    expect(announcer.message()).toContain(RISKS_WRITING_ANNOUNCEMENT);
    http.expectOne(REVIEW_URL).flush(readyRisks());
    await asking;
  });

  it('sends nothing when the version already has its explanations', async () => {
    await loaded(readyRisks());

    await store.requestForVersionOnScreen(PROJECT_ID);

    expect(store.viewState()).toBe('ready');
  });

  it('keeps the findings and says why when no model is configured, and offers no retry reason', async () => {
    await loaded();

    const asking = store.requestForVersionOnScreen(PROJECT_ID);
    failWith('Plans.RiskReviewLlmNotConfigured', 503);
    await asking;

    expect(store.viewState()).toBe('unavailable');
    expect(store.unavailableReason()).toBe('NotConfigured');
    expect(store.risks()?.unassignable).toHaveLength(2);
  });

  it('keeps the findings and marks the request failed on any other error', async () => {
    await loaded();

    const asking = store.requestForVersionOnScreen(PROJECT_ID);
    failWith('Plans.RiskReviewInvalid', 503);
    await asking;

    expect(store.viewState()).toBe('unavailable');
    expect(store.unavailableReason()).toBe('Failed');
    expect(announcer.message()).toContain(RISKS_UNAVAILABLE_ANNOUNCEMENT);
  });

  it('asks again on retry and shows the answer', async () => {
    await loaded();
    const first = store.requestForVersionOnScreen(PROJECT_ID);
    failWith('Plans.RiskReviewInvalid', 503);
    await first;

    const again = store.retry(PROJECT_ID);
    expect(store.viewState()).toBe('loading');
    http.expectOne(REVIEW_URL).flush(readyRisks());
    await again;

    expect(store.viewState()).toBe('ready');
    expect(store.unavailableReason()).toBeNull();
  });

  it('reads the latest plan when the version is gone', async () => {
    await loaded();

    const asking = store.requestForVersionOnScreen(PROJECT_ID);
    http
      .expectOne(REVIEW_URL)
      .flush({ title: 'Gone', status: 404 }, { status: 404, statusText: 'Not Found' });
    await Promise.resolve();
    http.expectOne(LATEST_URL).flush(planVersion({ risks: notRequestedRisks() }));
    await asking;

    expect(store.viewState()).toBe('loading');
  });

  it('reads the latest plan only once when the version is gone again, then shows the failure', async () => {
    await loaded();
    const gone = { title: 'Gone', status: 404 };
    const notFound = { status: 404, statusText: 'Not Found' };

    const first = store.requestForVersionOnScreen(PROJECT_ID);
    http.expectOne(REVIEW_URL).flush(gone, notFound);
    await Promise.resolve();
    http.expectOne(LATEST_URL).flush(planVersion({ risks: notRequestedRisks() }));
    await first;
    const second = store.requestForVersionOnScreen(PROJECT_ID);
    http.expectOne(REVIEW_URL).flush(gone, notFound);
    await second;

    http.expectNone(LATEST_URL);
    expect(store.viewState()).toBe('unavailable');
    expect(store.unavailableReason()).toBe('Failed');
  });

  it('ignores an answer that arrives after a reset', async () => {
    await loaded();

    const asking = store.requestForVersionOnScreen(PROJECT_ID);
    store.reset();
    http.expectOne(REVIEW_URL).flush(readyRisks());
    await asking;

    expect(store.viewState()).toBe('loading');
    expect(store.risks()?.reviewStatus).toBe('NotRequested');
  });

  describe('the task lists open or closed', () => {
    it('are all closed at first', async () => {
      await loaded();

      expect(store.openFindingIds().size).toBe(0);
    });

    it('opens a finding on the first toggle and closes it on the second', async () => {
      await loaded();

      store.toggleFinding('R4');
      store.toggleFinding('R5');
      expect([...store.openFindingIds()]).toEqual(['R4', 'R5']);
      store.toggleFinding('R4');

      expect([...store.openFindingIds()]).toEqual(['R5']);
    });

    it('does nothing before a plan is loaded', () => {
      store.toggleFinding('R4');

      expect(store.openFindingIds().size).toBe(0);
    });

    it('closes them all when a new plan version arrives', async () => {
      await loaded();
      store.toggleFinding('R4');

      const reading = plan.loadLatest(PROJECT_ID);
      http
        .expectOne(LATEST_URL)
        .flush(
          planVersion({ versionId: 'next-version', risks: notRequestedRisks('next-version') }),
        );
      await reading;

      expect(store.openFindingIds().size).toBe(0);
    });

    it('are forgotten on reset', async () => {
      await loaded();
      store.toggleFinding('R4');

      store.reset();

      expect(store.openFindingIds().size).toBe(0);
    });
  });

  describe('the region open or closed', () => {
    it('is open by default when there are findings', async () => {
      await loaded();

      expect(store.isExpanded(PROJECT_ID)).toBe(true);
    });

    it('is closed by default when there are none', async () => {
      await loaded(noRisks());

      expect(store.isExpanded(PROJECT_ID)).toBe(false);
    });

    it('follows the choice of the user over the default', async () => {
      await loaded();

      store.setExpanded(PROJECT_ID, false);

      expect(store.isExpanded(PROJECT_ID)).toBe(false);
    });
  });

  it('sends no review request for an older version', async () => {
    const loading = plan.loadLatest(PROJECT_ID);
    http.expectOne(LATEST_URL).flush(planVersion({ isCurrent: false, risks: notRequestedRisks() }));
    await loading;

    await store.requestForVersionOnScreen(PROJECT_ID);

    http.expectNone(REVIEW_URL);
  });
});
