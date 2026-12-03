import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ToastService } from '../../../core/toast/toast.service';
import { MEMBER_BEN, planTask, planVersion, VERSION_ID } from '../testing/planning.testing';
import { planFilter } from '../testing/plan-hierarchy.testing';
import { PROJECT_ID } from '../testing/projects.testing';
import { DocumentAnnouncer } from './document-announcer.store';
import {
  APPLY_FAILED_MESSAGE,
  APPLY_UNAVAILABLE_MESSAGE,
  PIN_CONFLICT_MESSAGE,
  PIN_SAVE_FAILED_MESSAGE,
  UNPIN_FAILED_MESSAGE,
} from './plan-messages';
import { PlanStore } from './plan.store';

const VERSIONS_URL = `/api/projects/${PROJECT_ID}/plan-versions`;
const LATEST_URL = `${VERSIONS_URL}/latest`;
const PIN_URL = `${VERSIONS_URL}/${VERSION_ID}/pin-changes`;
const APPLY_URL = `${VERSIONS_URL}/${VERSION_ID}/suggestions/SG1/apply`;
const CREATED = { status: 201, statusText: 'Created' };

describe('PlanStore pins and suggestions', () => {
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

  async function settle(): Promise<void> {
    for (let hop = 0; hop < 10; hop++) {
      await Promise.resolve();
    }
  }

  describe('pinning a task', () => {
    it('shows a toast for a pin from a row, and none when the node dialog asks for a spoken line only', async () => {
      await loaded();
      const toasts = TestBed.inject(ToastService);

      const fromDialog = store.changePin('T1', MEMBER_BEN, 'notice');
      http.expectOne(PIN_URL).flush(planVersion({ number: 2 }), CREATED);
      await fromDialog;
      expect(announcer.message()).toContain('T1 pinned to');
      expect(toasts.toast()).toBeNull();

      const fromRow = store.changePin('T1', null);
      http.expectOne(PIN_URL).flush(planVersion({ number: 3 }), CREATED);
      await fromRow;
      expect(toasts.toast()).not.toBeNull();
    });

    it('sends the task and the person, then shows the new version and says so', async () => {
      await loaded();

      const pinning = store.changePin('T1', MEMBER_BEN);
      expect(store.pinningTaskId()).toBe('T1');
      const request = http.expectOne(PIN_URL);
      request.flush(
        planVersion({
          number: 2,
          pinChanges: [
            {
              taskId: 'T1',
              fromMemberId: null,
              fromMemberName: null,
              toMemberId: MEMBER_BEN,
              toMemberName: 'Ben Cole',
            },
          ],
          tasks: [planTask({ pinnedMemberId: MEMBER_BEN, pinnedMemberName: 'Ben Cole' })],
        }),
        CREATED,
      );

      expect(await pinning).toBe('saved');
      expect(request.request.body).toEqual({ taskId: 'T1', memberId: MEMBER_BEN });
      expect(store.plan()?.number).toBe(2);
      expect(store.pinningTaskId()).toBeNull();
      expect(store.saving()).toBe(false);
      expect(announcer.message()).toBe(
        'T1 pinned to Ben Cole. Now plan version 2. Assignments were recalculated.',
      );
    });

    it('says moved from, in one call, when a pinned task gets another person', async () => {
      await loaded();

      const pinning = store.changePin('T1', MEMBER_BEN);
      http.expectOne(PIN_URL).flush(
        planVersion({
          number: 2,
          pinChanges: [
            {
              taskId: 'T1',
              fromMemberId: 'anna',
              fromMemberName: 'Anna Berg',
              toMemberId: MEMBER_BEN,
              toMemberName: 'Ben Cole',
            },
          ],
        }),
        CREATED,
      );
      await pinning;

      expect(announcer.message()).toContain('T1 moved from Anna Berg to Ben Cole.');
    });

    it('says why the task is unassigned when the pin left it without a person', async () => {
      await loaded();

      const pinning = store.changePin('T1', MEMBER_BEN);
      http.expectOne(PIN_URL).flush(
        planVersion({
          number: 2,
          tasks: [
            planTask({
              pinnedMemberId: MEMBER_BEN,
              pinnedMemberName: 'Ben Cole',
              unassignedReason: 'PinnedMemberNotQualified',
              assignments: [],
            }),
          ],
        }),
        CREATED,
      );
      await pinning;

      expect(announcer.message()).toContain('T1 is unassigned: Ben Cole is not qualified.');
    });

    it('unpins with a null person', async () => {
      await loaded();

      const unpinning = store.changePin('T1', null);
      const request = http.expectOne(PIN_URL);
      request.flush(planVersion({ number: 2 }), CREATED);

      expect(await unpinning).toBe('saved');
      expect(request.request.body).toEqual({ taskId: 'T1', memberId: null });
      expect(announcer.message()).toBe(
        'T1 unpinned. Now plan version 2. Assignments were recalculated.',
      );
    });

    it('sends the filters and shows the 201 as the filtered view', async () => {
      await loaded();
      const filtering = store.applyFilter({ q: 'api', layer: 'Backend' });
      http
        .expectOne(`${VERSIONS_URL}/${VERSION_ID}?q=api&layer=Backend`)
        .flush(planVersion({ filter: planFilter({ q: 'api', layer: 'Backend' }) }));
      await filtering;

      const pinning = store.changePin('T1', MEMBER_BEN);
      const request = http.expectOne((candidate) => candidate.url === PIN_URL);
      request.flush(planVersion({ number: 2 }), CREATED);
      await pinning;

      expect(request.request.params.get('q')).toBe('api');
      expect(request.request.params.get('layer')).toBe('Backend');
      expect(store.filter()).toEqual({ q: 'api', layer: 'Backend' });
    });

    it('keeps the message for the dialog on a 400 and does not reload', async () => {
      await loaded();

      const pinning = store.changePin('T1', MEMBER_BEN);
      http.expectOne(PIN_URL).flush(
        {
          title: 'Invalid',
          status: 400,
          errors: { memberId: ['This person is not in the pool.'] },
        },
        { status: 400, statusText: 'Bad Request' },
      );

      expect(await pinning).toBe('invalid');
      expect(store.pinError()).toBe('This person is not in the pool.');
      expect(store.pinningTaskId()).toBeNull();
      expect(store.plan()?.number).toBe(1);
    });

    it('shows a plain message for the dialog on a network or server failure, and clears it on dismiss', async () => {
      await loaded();

      const pinning = store.changePin('T1', MEMBER_BEN);
      http.expectOne(PIN_URL).flush(null, { status: 500, statusText: 'Error' });

      expect(await pinning).toBe('failed');
      expect(store.pinError()).toBe(PIN_SAVE_FAILED_MESSAGE);
      store.dismissPinError();
      expect(store.pinError()).toBeNull();
    });

    it('puts a failed unpin in the alert, as there is no dialog', async () => {
      await loaded();

      const unpinning = store.changePin('T1', null);
      http.expectOne(PIN_URL).flush(null, { status: 500, statusText: 'Error' });

      expect(await unpinning).toBe('failed');
      expect(store.alert()?.message).toBe(UNPIN_FAILED_MESSAGE);
      expect(store.pinError()).toBeNull();
    });

    it('reads the latest version again on a 409 and says the pin was not saved', async () => {
      await loaded();

      const pinning = store.changePin('T1', MEMBER_BEN);
      http
        .expectOne(PIN_URL)
        .flush(
          { title: 'Stale', status: 409, code: 'Plans.VersionStale' },
          { status: 409, statusText: 'Conflict' },
        );
      await settle();
      http.expectOne(LATEST_URL).flush(planVersion({ number: 3, versionId: 'newer' }));

      expect(await pinning).toBe('reloaded');
      expect(store.plan()?.number).toBe(3);
      expect(store.alert()?.message).toBe(PIN_CONFLICT_MESSAGE);
    });

    it('does nothing without a plan', async () => {
      expect(await store.changePin('T1', MEMBER_BEN)).toBe('failed');
    });
  });

  describe('applying a suggestion', () => {
    it('posts the apply, shows the new version and confirms with the way to undo it', async () => {
      await loaded();

      const applying = store.applySuggestion('SG1', ['T1', 'T2']);
      expect(store.applyingId()).toBe('SG1');
      const request = http.expectOne(APPLY_URL);
      request.flush(planVersion({ number: 2 }), CREATED);

      expect(await applying).toBe('saved');
      expect(request.request.body).toBeNull();
      expect(store.plan()?.number).toBe(2);
      expect(store.applyingId()).toBeNull();
      expect(announcer.message()).toBe(
        'Applied suggestion SG1. Now plan version 2. To undo, unpin T1, T2.',
      );
    });

    it('shows a failure under the suggestion it belongs to', async () => {
      await loaded();

      const applying = store.applySuggestion('SG1', ['T1']);
      http.expectOne(APPLY_URL).flush(null, { status: 500, statusText: 'Error' });

      expect(await applying).toBe('failed');
      expect(store.applyError()).toEqual({
        suggestionId: 'SG1',
        message: APPLY_FAILED_MESSAGE,
      });
      expect(store.applyingId()).toBeNull();
    });

    it('reads the latest version again when the suggestion is gone', async () => {
      await loaded();

      const applying = store.applySuggestion('SG1', ['T1']);
      http
        .expectOne(APPLY_URL)
        .flush(
          { title: 'Gone', status: 404, code: 'Plans.SuggestionNotFound' },
          { status: 404, statusText: 'Not Found' },
        );
      await settle();
      http.expectOne(LATEST_URL).flush(planVersion({ number: 3, versionId: 'newer' }));

      expect(await applying).toBe('reloaded');
      expect(store.plan()?.number).toBe(3);
      expect(store.alert()?.message).toBe(APPLY_UNAVAILABLE_MESSAGE);
    });
  });
});
