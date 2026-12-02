import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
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
});
