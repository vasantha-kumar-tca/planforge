import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { planVersion, VERSION_ID } from '../testing/planning.testing';
import { OLDER_VERSION_ID, versionComparison, versionList } from '../testing/plan-version.testing';
import { PROJECT_ID } from '../testing/projects.testing';
import { DocumentAnnouncer } from './document-announcer.store';
import {
  COMPARE_FAILED_MESSAGE,
  COMPARE_SAME_VERSION_MESSAGE,
  RESTORE_FAILED_MESSAGE,
  RESTORE_STALE_MESSAGE,
} from './plan-version-messages';
import { PlanVersionsStore } from './plan-versions.store';
import { PlanStore } from './plan.store';

const VERSIONS_URL = `/api/projects/${PROJECT_ID}/plan-versions`;
const RESTORE_URL = `${VERSIONS_URL}/${OLDER_VERSION_ID}/restore`;

describe('PlanVersionsStore', () => {
  let store: PlanVersionsStore;
  let plan: PlanStore;
  let http: HttpTestingController;
  let announcer: DocumentAnnouncer;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        PlanStore,
        PlanVersionsStore,
        DocumentAnnouncer,
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    store = TestBed.inject(PlanVersionsStore);
    plan = TestBed.inject(PlanStore);
    http = TestBed.inject(HttpTestingController);
    announcer = TestBed.inject(DocumentAnnouncer);
  });

  afterEach(() => {
    http.verify();
  });

  async function listed(): Promise<void> {
    const loading = store.loadList(PROJECT_ID);
    http.expectOne(VERSIONS_URL).flush(versionList());
    await loading;
  }

  async function loadedPlan(): Promise<void> {
    const loading = plan.loadLatest(PROJECT_ID);
    http.expectOne(`${VERSIONS_URL}/latest`).flush(planVersion());
    await loading;
  }

  function compareRequest(): ReturnType<HttpTestingController['expectOne']> {
    return http.expectOne((candidate) => candidate.url === `${VERSIONS_URL}/compare`);
  }

  describe('the list', () => {
    it('starts empty and idle', () => {
      expect(store.versions()).toEqual([]);
      expect(store.listStatus()).toBe('idle');
      expect(store.current()).toBeNull();
      expect(store.hasSeveralVersions()).toBe(false);
    });

    it('loads the versions and finds the current one', async () => {
      const loading = store.loadList(PROJECT_ID);
      expect(store.listStatus()).toBe('loading');
      http.expectOne(VERSIONS_URL).flush(versionList());
      await loading;

      expect(store.listStatus()).toBe('loaded');
      expect(store.versions()).toHaveLength(3);
      expect(store.current()?.number).toBe(3);
      expect(store.hasSeveralVersions()).toBe(true);
    });

    it('fails and can be asked again', async () => {
      const loading = store.loadList(PROJECT_ID);
      http.expectOne(VERSIONS_URL).flush(null, { status: 500, statusText: 'Error' });
      await loading;
      expect(store.listStatus()).toBe('failed');

      await listed();
      expect(store.listStatus()).toBe('loaded');
    });

    it('uses only the answer to the latest read', async () => {
      const first = store.loadList(PROJECT_ID);
      const second = store.loadList(PROJECT_ID);
      const [one, two] = http.match(VERSIONS_URL);
      one.flush({ versions: [] });
      two.flush(versionList());
      await Promise.all([first, second]);

      expect(store.versions()).toHaveLength(3);
    });
  });

  describe('compare', () => {
    function ask(): Promise<void> {
      return store.compare(PROJECT_ID, OLDER_VERSION_ID, VERSION_ID);
    }

    it('holds the comparison the API computed', async () => {
      const asking = ask();
      expect(store.compareStatus()).toBe('loading');
      const request = compareRequest();
      expect(request.request.params.get('from')).toBe(OLDER_VERSION_ID);
      expect(request.request.params.get('to')).toBe(VERSION_ID);
      request.flush(versionComparison());
      await asking;

      expect(store.compareStatus()).toBe('ready');
      expect(store.comparison()?.toNumber).toBe(3);
    });

    it('shows its own sentence for the same version', async () => {
      const asking = ask();
      compareRequest().flush(
        { title: 'Bad', status: 400, code: 'Plans.CompareSameVersion' },
        { status: 400, statusText: 'Bad' },
      );
      await asking;

      expect(store.compareStatus()).toBe('failed');
      expect(store.compareError()).toBe(COMPARE_SAME_VERSION_MESSAGE);
    });

    it('retries the same question after a failure', async () => {
      const asking = ask();
      compareRequest().flush(null, { status: 500, statusText: 'Error' });
      await asking;
      expect(store.compareError()).toBe(COMPARE_FAILED_MESSAGE);

      const retrying = store.retryCompare();
      compareRequest().flush(versionComparison());
      await retrying;

      expect(store.compareStatus()).toBe('ready');
      expect(store.compareError()).toBeNull();
    });

    it('does nothing on retry without a question', async () => {
      await store.retryCompare();

      expect(store.compareStatus()).toBe('idle');
    });

    it('forgets the comparison when closed, and ignores a late answer', async () => {
      const asking = ask();
      store.closeComparison();
      compareRequest().flush(versionComparison());
      await asking;

      expect(store.comparison()).toBeNull();
      expect(store.compareStatus()).toBe('idle');
    });
  });

  describe('restore', () => {
    it('makes the restored version the plan on screen and announces it', async () => {
      await loadedPlan();
      await listed();

      const restoring = store.restore(PROJECT_ID, OLDER_VERSION_ID);
      expect(store.restoreStatus()).toBe('busy');
      const request = http.expectOne(RESTORE_URL);
      expect(request.request.body).toEqual({ currentVersionId: VERSION_ID });
      request.flush(planVersion({ versionId: 'v4', number: 4 }), {
        status: 201,
        statusText: 'Created',
      });
      const outcome = await restoring;
      http.expectOne(VERSIONS_URL).flush(versionList());

      expect(outcome).toBe('restored');
      expect(store.restoreStatus()).toBe('idle');
      expect(plan.plan()?.number).toBe(4);
      expect(announcer.message()).toContain('Version 4 is now current, restored from version 1.');
    });

    it('reads the list first when it is not here yet', async () => {
      await loadedPlan();

      const restoring = store.restore(PROJECT_ID, OLDER_VERSION_ID);
      http.expectOne(VERSIONS_URL).flush(versionList());
      for (let hop = 0; hop < 10; hop++) {
        await Promise.resolve();
      }
      http.expectOne(RESTORE_URL).flush(planVersion({ number: 4 }));
      await restoring;
      http.expectOne(VERSIONS_URL).flush(versionList());

      expect(plan.plan()?.number).toBe(4);
    });

    it('reports a plan that moved on as stale', async () => {
      await loadedPlan();
      await listed();

      const restoring = store.restore(PROJECT_ID, OLDER_VERSION_ID);
      http
        .expectOne(RESTORE_URL)
        .flush({ title: 'Stale', status: 409 }, { status: 409, statusText: 'Conflict' });
      const outcome = await restoring;

      expect(outcome).toBe('stale');
      expect(store.restoreStatus()).toBe('error');
      expect(store.restoreError()).toBe(RESTORE_STALE_MESSAGE);
      expect(store.isStale()).toBe(true);
    });

    it('shows the sentence of a 400 and is not stale', async () => {
      await loadedPlan();
      await listed();

      const restoring = store.restore(PROJECT_ID, OLDER_VERSION_ID);
      http
        .expectOne(RESTORE_URL)
        .flush(
          { title: 'Bad', status: 400, detail: 'Already current.' },
          { status: 400, statusText: 'Bad' },
        );
      const outcome = await restoring;

      expect(outcome).toBe('failed');
      expect(store.restoreError()).toBe('Already current.');
      expect(store.isStale()).toBe(false);
    });

    it('fails clearly for a version that is not in the list', async () => {
      await loadedPlan();
      await listed();

      const outcome = await store.restore(PROJECT_ID, 'unknown');

      expect(outcome).toBe('failed');
      expect(store.restoreError()).toBe(RESTORE_FAILED_MESSAGE);
    });

    it('forgets the failure when dismissed', async () => {
      await loadedPlan();
      await listed();
      const restoring = store.restore(PROJECT_ID, OLDER_VERSION_ID);
      http.expectOne(RESTORE_URL).flush(null, { status: 500, statusText: 'Error' });
      await restoring;

      store.dismissRestoreError();

      expect(store.restoreStatus()).toBe('idle');
      expect(store.restoreError()).toBeNull();
    });
  });

  it('forgets everything on reset', async () => {
    await listed();

    store.reset();

    expect(store.versions()).toEqual([]);
    expect(store.listStatus()).toBe('idle');
    expect(store.comparison()).toBeNull();
  });
});
