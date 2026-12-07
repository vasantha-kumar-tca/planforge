import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ToastService } from '../../../core/toast/toast.service';
import { planFilter } from '../testing/plan-hierarchy.testing';
import { planVersion, VERSION_ID } from '../testing/planning.testing';
import { PROJECT_ID } from '../testing/projects.testing';
import { DocumentAnnouncer } from './document-announcer.store';
import { PlanStore } from './plan.store';

const VERSIONS_URL = `/api/projects/${PROJECT_ID}/plan-versions`;
const LATEST_URL = `${VERSIONS_URL}/latest`;
const CHANGE_URL = `${VERSIONS_URL}/${VERSION_ID}/estimate-changes`;

describe('PlanStore', () => {
  let store: PlanStore;
  let http: HttpTestingController;
  let announcer: DocumentAnnouncer;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [PlanStore, DocumentAnnouncer, provideHttpClient(), provideHttpClientTesting()],
    });
    store = TestBed.inject(PlanStore);
    http = TestBed.inject(HttpTestingController);
    announcer = TestBed.inject(DocumentAnnouncer);
  });

  afterEach(() => {
    http.verify();
  });

  async function loaded(): Promise<void> {
    const loading = store.loadLatest(PROJECT_ID);
    http.expectOne(LATEST_URL).flush(planVersion());
    await loading;
  }

  /** Lets the store's promises run a few hops, after the test flushed a request. */
  async function settle(): Promise<void> {
    for (let hop = 0; hop < 10; hop++) {
      await Promise.resolve();
    }
  }

  /** A change the API refuses in a way that makes the store read the latest version (now 3). */
  async function changeRefusedWith(status: number, body: object | null): Promise<string> {
    await loaded();
    store.startEdit('T2');
    const changing = store.changeEstimate('T2', 24);
    http.expectOne(CHANGE_URL).flush(body, { status, statusText: 'Error' });
    await settle();
    http.expectOne(LATEST_URL).flush(planVersion({ number: 3, versionId: 'newer' }));
    return await changing;
  }

  describe('loading the latest plan', () => {
    it('keeps the version as the API sent it', async () => {
      await loaded();

      expect(store.loadStatus()).toBe('loaded');
      expect(store.plan()).toEqual(planVersion());
    });

    it('says not found on a 404 Plans.NoPlanYet', async () => {
      const loading = store.loadLatest(PROJECT_ID);
      http
        .expectOne(LATEST_URL)
        .flush(
          { title: 'No plan', status: 404, code: 'Plans.NoPlanYet' },
          { status: 404, statusText: 'Not Found' },
        );
      await loading;

      expect(store.loadStatus()).toBe('notFound');
      expect(store.plan()).toBeNull();
    });

    it('treats a 404 without that code as a failure to load', async () => {
      const loading = store.loadLatest(PROJECT_ID);
      http.expectOne(LATEST_URL).flush(null, { status: 404, statusText: 'Not Found' });
      await loading;

      expect(store.loadStatus()).toBe('failed');
    });

    it('says failed on any other error and keeps nothing', async () => {
      const loading = store.loadLatest(PROJECT_ID);
      http.expectOne(LATEST_URL).flush(null, { status: 500, statusText: 'Server Error' });
      await loading;

      expect(store.loadStatus()).toBe('failed');
      expect(store.plan()).toBeNull();
    });

    it('forgets everything on reset', async () => {
      await loaded();
      store.startEdit('T1');

      store.reset();

      expect(store.plan()).toBeNull();
      expect(store.editingTaskId()).toBeNull();
      expect(store.loadStatus()).toBe('idle');
    });
  });

  describe('the tree and its selectors', () => {
    it('exposes the parts of the version the API sent', async () => {
      await loaded();

      expect(store.epics().map((epic) => epic.epicId)).toEqual(['E1', 'E2']);
      expect(store.filterOptions()?.layers).toEqual(['Database', 'Backend', 'Frontend']);
      expect(store.showing()).toEqual({ matched: 3, total: 3 });
      expect(store.tasksById().get('T2')?.title).toBe('Build the API');
      expect(store.isFiltered()).toBe(false);
    });

    it('has nothing before a plan is loaded', () => {
      expect(store.epics()).toEqual([]);
      expect(store.showing()).toBeNull();
    });
  });

  describe('filtering', () => {
    const FILTERED_URL = `${VERSIONS_URL}/${VERSION_ID}`;

    it('asks the API for the same version with the filters and shows "n of m"', async () => {
      await loaded();

      const filtering = store.applyFilter({ q: 'api', status: 'Assigned' });
      expect(store.reloading()).toBe(true);
      http.expectOne(`${FILTERED_URL}?q=api&status=Assigned`).flush(
        planVersion({
          filter: planFilter({ q: 'api', status: 'Assigned', matchedTaskCount: 1 }),
        }),
      );
      await filtering;

      expect(store.filter()).toEqual({ q: 'api', status: 'Assigned' });
      expect(store.isFiltered()).toBe(true);
      expect(store.showing()).toEqual({ matched: 1, total: 3 });
      expect(store.loadStatus()).toBe('loaded');
    });

    it('shows the whole plan again on clear', async () => {
      await loaded();
      const filtering = store.applyFilter({ layer: 'Backend' });
      http.expectOne(`${FILTERED_URL}?layer=Backend`).flush(planVersion());
      await filtering;

      const clearing = store.clearFilters();
      http.expectOne(FILTERED_URL).flush(planVersion());
      await clearing;

      expect(store.filter()).toEqual({});
      expect(store.isFiltered()).toBe(false);
    });

    it('uses only the answer to the latest request, even when an earlier one arrives last', async () => {
      await loaded();

      const first = store.applyFilter({ q: 'a' });
      const second = store.applyFilter({ q: 'ab' });
      const firstRequest = http.expectOne(`${FILTERED_URL}?q=a`);
      const secondRequest = http.expectOne(`${FILTERED_URL}?q=ab`);
      secondRequest.flush(planVersion({ filter: planFilter({ q: 'ab', matchedTaskCount: 1 }) }));
      await second;
      firstRequest.flush(planVersion({ filter: planFilter({ q: 'a', matchedTaskCount: 2 }) }));
      await first;

      expect(store.filter()).toEqual({ q: 'ab' });
      expect(store.showing()?.matched).toBe(1);
      expect(store.loadStatus()).toBe('loaded');
    });

    it('keeps the plan and offers a retry when the filters cannot be applied', async () => {
      await loaded();

      const filtering = store.applyFilter({ q: 'api' });
      http
        .expectOne(`${FILTERED_URL}?q=api`)
        .flush(null, { status: 500, statusText: 'Server Error' });
      await filtering;

      expect(store.plan()).toEqual(planVersion());
      expect(store.filter()).toEqual({});
      expect(store.alert()?.message).toBe('Could not apply the filters.');
      expect(store.canRetryFilter()).toBe(true);

      const retrying = store.retryFilter();
      http.expectOne(`${FILTERED_URL}?q=api`).flush(planVersion());
      await retrying;

      expect(store.filter()).toEqual({ q: 'api' });
      expect(store.alert()).toBeNull();
      expect(store.canRetryFilter()).toBe(false);
    });

    it('clears the filters and loads the whole plan on a 400', async () => {
      await loaded();

      const filtering = store.applyFilter({ assignee: 'gone' });
      http
        .expectOne(`${FILTERED_URL}?assignee=gone`)
        .flush(
          { title: 'Validation failed', status: 400 },
          { status: 400, statusText: 'Bad Request' },
        );
      await settle();
      http.expectOne(FILTERED_URL).flush(planVersion());
      await filtering;

      expect(store.filter()).toEqual({});
      expect(store.alert()?.message).toBe(
        'These filters are no longer valid, so they were cleared.',
      );
      expect(store.canRetryFilter()).toBe(false);
    });

    it('does nothing without a plan', async () => {
      await store.applyFilter({ q: 'api' });

      http.expectNone(() => true);
      expect(store.filter()).toEqual({});
    });

    it('is ignored while an estimate is saving', async () => {
      await loaded();
      store.startEdit('T2');
      const changing = store.changeEstimate('T2', 24);

      await store.applyFilter({ q: 'api' });

      http.expectOne(CHANGE_URL).flush(planVersion({ number: 2 }));
      await changing;
      expect(store.filter()).toEqual({});
    });

    it('sends the current filters with an estimate change and shows the 201 as it is', async () => {
      await loaded();
      const filtering = store.applyFilter({ layer: 'Backend' });
      http.expectOne(`${FILTERED_URL}?layer=Backend`).flush(planVersion());
      await filtering;
      store.startEdit('T2');

      const changing = store.changeEstimate('T2', 24);
      const filteredView = planVersion({
        number: 2,
        filter: planFilter({ layer: 'Backend', matchedTaskCount: 1 }),
      });
      http.expectOne(`${CHANGE_URL}?layer=Backend`).flush(filteredView, {
        status: 201,
        statusText: 'Created',
      });
      await changing;

      expect(store.plan()).toEqual(filteredView);
      expect(store.filter()).toEqual({ layer: 'Backend' });
    });

    it('drops a filter answer that an estimate change has overtaken', async () => {
      await loaded();
      const filtering = store.applyFilter({ q: 'old' });
      const staleRequest = http.expectOne(`${FILTERED_URL}?q=old`);
      // The edit is started from the version on screen, after the filter read began.
      const changing = store.changeEstimate('T2', 24);
      http
        .expectOne(CHANGE_URL)
        .flush(planVersion({ number: 2 }), { status: 201, statusText: 'Created' });
      await changing;
      staleRequest.flush(planVersion({ number: 1 }));
      await filtering;

      expect(store.plan()?.number).toBe(2);
    });

    it('keeps the filters the save was sent with when a read answers before the save', async () => {
      await loaded();
      const filtering = store.applyFilter({ q: 'new' });
      const readRequest = http.expectOne(`${FILTERED_URL}?q=new`);
      store.startEdit('T2');
      const changing = store.changeEstimate('T2', 24);
      const saveRequest = http.expectOne(CHANGE_URL);

      readRequest.flush(planVersion({ filter: planFilter({ q: 'new', matchedTaskCount: 1 }) }));
      await filtering;
      expect(store.filter()).toEqual({});
      expect(store.editingTaskId()).toBe('T2');

      saveRequest.flush(planVersion({ number: 2 }), { status: 201, statusText: 'Created' });
      await changing;

      expect(store.plan()?.number).toBe(2);
      expect(store.filter()).toEqual({});
      expect(store.editingTaskId()).toBeNull();
      expect(store.loadStatus()).toBe('loaded');
    });

    it('is not left reading when a save overtook a read and then failed', async () => {
      await loaded();
      const filtering = store.applyFilter({ q: 'new' });
      const readRequest = http.expectOne(`${FILTERED_URL}?q=new`);
      const changing = store.changeEstimate('T2', 24);

      http.expectOne(CHANGE_URL).flush(null, { status: 500, statusText: 'Server Error' });
      await changing;
      readRequest.flush(planVersion());
      await filtering;

      expect(store.reloading()).toBe(false);
      expect(store.filter()).toEqual({});
    });

    it('gives the filter a new reference when a pick was ignored during a save, so controls reset', async () => {
      await loaded();
      const before = store.filter();
      store.startEdit('T2');
      const changing = store.changeEstimate('T2', 24);

      await store.applyFilter({ q: 'api' });

      expect(store.filter()).toEqual(before);
      expect(store.filter()).not.toBe(before);
      http.expectOne(CHANGE_URL).flush(planVersion({ number: 2 }));
      await changing;
    });

    it('gives the filter a new reference when the filters cannot be applied, so controls reset', async () => {
      await loaded();
      const before = store.filter();

      const filtering = store.applyFilter({ q: 'api' });
      http
        .expectOne(`${FILTERED_URL}?q=api`)
        .flush(null, { status: 500, statusText: 'Server Error' });
      await filtering;

      expect(store.filter()).toEqual(before);
      expect(store.filter()).not.toBe(before);
    });

    describe('the announcement of a filter result', () => {
      async function filterWith(matched: number): Promise<void> {
        const filtering = store.applyFilter({ q: 'api' });
        http
          .expectOne(`${FILTERED_URL}?q=api`)
          .flush(planVersion({ filter: planFilter({ q: 'api', matchedTaskCount: matched }) }));
        await filtering;
      }

      it('says how many tasks match', async () => {
        await loaded();
        await filterWith(2);

        expect(announcer.message()).toBe('2 tasks match.');
      });

      it('uses the singular for one task', async () => {
        await loaded();
        await filterWith(1);

        expect(announcer.message()).toBe('1 task matches.');
      });

      it('says when nothing matches', async () => {
        await loaded();
        await filterWith(0);

        expect(announcer.message()).toBe('No tasks match these filters.');
      });

      it('says nothing when the filters are cleared', async () => {
        await loaded();
        const clearing = store.clearFilters();
        http.expectOne(FILTERED_URL).flush(planVersion());
        await clearing;

        expect(announcer.message()).toBe('');
      });

      it('says nothing for an answer that was overtaken', async () => {
        await loaded();
        const first = store.applyFilter({ q: 'a' });
        const second = store.applyFilter({ q: 'ab' });
        const firstRequest = http.expectOne(`${FILTERED_URL}?q=a`);
        http
          .expectOne(`${FILTERED_URL}?q=ab`)
          .flush(planVersion({ filter: planFilter({ q: 'ab', matchedTaskCount: 1 }) }));
        await second;
        firstRequest.flush(planVersion({ filter: planFilter({ q: 'a', matchedTaskCount: 2 }) }));
        await first;

        expect(announcer.message()).toBe('1 task matches.');
      });
    });

    it('reads the latest version with the current filters after a conflict', async () => {
      await loaded();
      const filtering = store.applyFilter({ q: 'api' });
      http.expectOne(`${FILTERED_URL}?q=api`).flush(planVersion());
      await filtering;
      store.startEdit('T2');
      const changing = store.changeEstimate('T2', 24);
      http
        .expectOne(`${CHANGE_URL}?q=api`)
        .flush(
          { title: 'Stale', status: 409, code: 'Plans.VersionStale' },
          { status: 409, statusText: 'Conflict' },
        );
      await settle();

      http.expectOne(`${LATEST_URL}?q=api`).flush(planVersion({ number: 3 }));
      await changing;

      expect(store.plan()?.number).toBe(3);
    });

    it('forgets the filters on reset', async () => {
      await loaded();
      const filtering = store.applyFilter({ q: 'api' });
      http.expectOne(`${FILTERED_URL}?q=api`).flush(planVersion());
      await filtering;

      store.reset();

      expect(store.filter()).toEqual({});
    });
  });

  describe('editing an estimate', () => {
    it('opens and cancels the editor', async () => {
      await loaded();

      store.startEdit('T2');
      expect(store.editingTaskId()).toBe('T2');

      store.cancelEdit();
      expect(store.editingTaskId()).toBeNull();
    });

    it('replaces the plan with the new version and announces it', async () => {
      await loaded();
      store.startEdit('T2');

      const changing = store.changeEstimate('T2', 24);
      expect(store.saving()).toBe(true);
      const request = http.expectOne(CHANGE_URL);
      request.flush(planVersion({ number: 2, basedOnVersionNumber: 1 }), {
        status: 201,
        statusText: 'Created',
      });
      const outcome = await changing;

      expect(request.request.body).toEqual({ taskId: 'T2', estimatedHours: 24 });
      expect(outcome).toBe('saved');
      expect(store.plan()?.number).toBe(2);
      expect(store.saving()).toBe(false);
      expect(store.editingTaskId()).toBeNull();
      expect(announcer.message()).toBe(
        'Estimate saved. Now plan version 2. Assignments were recalculated.',
      );
    });

    it('only speaks the saved line, because the editor is in a dialog and a toast would sit under its backdrop', async () => {
      await loaded();
      const changing = store.changeEstimate('T2', 24);
      http
        .expectOne(CHANGE_URL)
        .flush(planVersion({ number: 2 }), { status: 201, statusText: 'Created' });
      await changing;

      expect(announcer.message()).toContain('Estimate saved.');
      expect(TestBed.inject(ToastService).toast()).toBeNull();
    });

    it('ignores cancel while a save is in flight', async () => {
      await loaded();
      store.startEdit('T2');
      const changing = store.changeEstimate('T2', 24);

      store.cancelEdit();

      expect(store.editingTaskId()).toBe('T2');
      http.expectOne(CHANGE_URL).flush(planVersion({ number: 2 }));
      await changing;
    });

    it('shows the API message under the field on a 400 and keeps the editor open', async () => {
      await loaded();
      store.startEdit('T2');
      const changing = store.changeEstimate('T2', 500);

      http.expectOne(CHANGE_URL).flush(
        {
          title: 'Validation failed',
          status: 400,
          errors: { estimatedHours: ['Hours must be above 0 and at most 80.'] },
        },
        { status: 400, statusText: 'Bad Request' },
      );

      expect(await changing).toBe('invalid');
      expect(store.fieldError()).toBe('Hours must be above 0 and at most 80.');
      expect(store.editingTaskId()).toBe('T2');
      expect(store.saving()).toBe(false);
      expect(store.plan()?.number).toBe(1);
    });

    it('falls back to a plain message when a 400 has no field message', async () => {
      await loaded();
      store.startEdit('T2');
      const changing = store.changeEstimate('T2', Number.NaN);

      http.expectOne(CHANGE_URL).flush(null, { status: 400, statusText: 'Bad Request' });

      expect(await changing).toBe('invalid');
      expect(store.fieldError()).toBe('Enter a valid number of hours.');
    });

    it('clears the field message when the editor is opened again', async () => {
      await loaded();
      store.startEdit('T2');
      const changing = store.changeEstimate('T2', 0);
      http.expectOne(CHANGE_URL).flush(null, { status: 400, statusText: 'Bad Request' });
      await changing;

      store.startEdit('T2');

      expect(store.fieldError()).toBeNull();
    });

    it('reads the latest plan again on a 409 and says so', async () => {
      const outcome = await changeRefusedWith(409, {
        title: 'Stale',
        status: 409,
        code: 'Plans.VersionStale',
      });

      expect(outcome).toBe('reloaded');
      expect(store.plan()?.number).toBe(3);
      expect(store.editingTaskId()).toBeNull();
      expect(store.alert()?.message).toBe(
        'The plan changed while you were editing. Your change was not saved. The latest version is shown.',
      );
      expect(announcer.message()).toContain('Plan version 3 loaded.');
    });

    it('reads the latest plan again on a 404', async () => {
      const outcome = await changeRefusedWith(404, {
        title: 'Not found',
        status: 404,
        code: 'Plans.VersionNotFound',
      });

      expect(outcome).toBe('reloaded');
      expect(store.plan()?.number).toBe(3);
    });

    it('reads the latest plan again when the task is gone', async () => {
      const outcome = await changeRefusedWith(400, {
        title: 'Unknown task',
        status: 400,
        code: 'Plans.UnknownTask',
        detail: 'Task T9 is not in this plan.',
      });

      expect(outcome).toBe('reloaded');
      expect(store.alert()).toEqual({
        message: 'This task is no longer in the plan. The latest plan is shown.',
        detail: 'Task T9 is not in this plan.',
        backToProjects: false,
      });
    });

    it('says the project is gone on any other 404, without reading the plan again', async () => {
      await loaded();
      store.startEdit('T2');
      const changing = store.changeEstimate('T2', 24);

      http
        .expectOne(CHANGE_URL)
        .flush({ title: 'Not found', status: 404 }, { status: 404, statusText: 'Not Found' });

      expect(await changing).toBe('gone');
      http.expectNone(LATEST_URL);
      expect(store.editingTaskId()).toBeNull();
      expect(store.plan()?.number).toBe(1);
      expect(store.alert()).toEqual({
        message: 'This project no longer exists. Your change was not saved.',
        detail: null,
        backToProjects: true,
      });
    });

    it('shows the first validation message of a 400 that is not about the hours', async () => {
      await loaded();
      store.startEdit('T2');
      const changing = store.changeEstimate('', 24);

      http.expectOne(CHANGE_URL).flush(
        {
          title: 'Validation failed',
          status: 400,
          errors: { taskId: ['The task ID is required.'] },
        },
        { status: 400, statusText: 'Bad Request' },
      );

      expect(await changing).toBe('invalid');
      expect(store.fieldError()).toBe('The task ID is required.');
    });

    it('keeps the editor and its value on a network or server failure', async () => {
      await loaded();
      store.startEdit('T2');
      const changing = store.changeEstimate('T2', 24);

      http.expectOne(CHANGE_URL).flush(null, { status: 500, statusText: 'Server Error' });

      expect(await changing).toBe('failed');
      expect(store.editingTaskId()).toBe('T2');
      expect(store.alert()?.message).toBe(
        'Could not save the estimate. Your value is still here. Try again.',
      );
      expect(store.saving()).toBe(false);
    });

    it('does nothing without a plan', async () => {
      expect(await store.changeEstimate('T1', 8)).toBe('failed');
    });
  });

  describe('older versions', () => {
    const OLDER_URL = `${VERSIONS_URL}/older`;

    it('is not read-only while the current version is on screen', async () => {
      await loaded();

      expect(store.isReadOnly()).toBe(false);
    });

    it('shows an older version read-only, with the filters', async () => {
      const loading = store.loadVersion(PROJECT_ID, 'older');
      http.expectOne(OLDER_URL).flush(planVersion({ isCurrent: false, number: 1 }));
      await loading;

      expect(store.plan()?.number).toBe(1);
      expect(store.isReadOnly()).toBe(true);
      expect(store.versionMissing()).toBe(false);
    });

    it('says the version is missing on 404 and keeps the plan on screen', async () => {
      await loaded();

      const loading = store.loadVersion(PROJECT_ID, 'older');
      http.expectOne(OLDER_URL).flush(null, { status: 404, statusText: 'Not Found' });
      await loading;

      expect(store.versionMissing()).toBe(true);
      expect(store.plan()?.versionId).toBe(VERSION_ID);
      expect(store.loadStatus()).toBe('loaded');
    });

    it('fails to load the version on other errors', async () => {
      const loading = store.loadVersion(PROJECT_ID, 'older');
      http.expectOne(OLDER_URL).flush(null, { status: 500, statusText: 'Error' });
      await loading;

      expect(store.loadStatus()).toBe('failed');
      expect(store.versionMissing()).toBe(false);
    });

    it('clears the missing version when the latest plan is read again', async () => {
      const loading = store.loadVersion(PROJECT_ID, 'older');
      http.expectOne(OLDER_URL).flush(null, { status: 404, statusText: 'Not Found' });
      await loading;

      await loaded();

      expect(store.versionMissing()).toBe(false);
      expect(store.isReadOnly()).toBe(false);
    });

    it('shows a restored version in place of the older one', async () => {
      const loading = store.loadVersion(PROJECT_ID, 'older');
      http.expectOne(OLDER_URL).flush(planVersion({ isCurrent: false, number: 1 }));
      await loading;

      store.showRestored(planVersion({ number: 4 }), {});

      expect(store.plan()?.number).toBe(4);
      expect(store.isReadOnly()).toBe(false);
    });
  });
});
