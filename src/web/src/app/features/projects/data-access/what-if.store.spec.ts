import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { planVersion, VERSION_ID } from '../testing/planning.testing';
import { versionList } from '../testing/plan-version.testing';
import { PROJECT_ID } from '../testing/projects.testing';
import { leaveChange, preview, previewWithQuestion } from '../testing/what-if.testing';
import { DocumentAnnouncer } from './document-announcer.store';
import { PlanVersionsStore } from './plan-versions.store';
import { PlanStore } from './plan.store';
import { WHAT_IF_FIELD_ERROR, WHAT_IF_UNAVAILABLE_MESSAGE } from './what-if-messages';
import { WhatIfStore } from './what-if.store';

const VERSIONS_URL = `/api/projects/${PROJECT_ID}/plan-versions`;
const WHAT_IF_URL = `${VERSIONS_URL}/${VERSION_ID}/what-if`;

describe('WhatIfStore', () => {
  let store: WhatIfStore;
  let plan: PlanStore;
  let http: HttpTestingController;
  let announcer: DocumentAnnouncer;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [
        PlanStore,
        PlanVersionsStore,
        WhatIfStore,
        DocumentAnnouncer,
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    store = TestBed.inject(WhatIfStore);
    plan = TestBed.inject(PlanStore);
    http = TestBed.inject(HttpTestingController);
    announcer = TestBed.inject(DocumentAnnouncer);
    const loading = plan.loadLatest(PROJECT_ID);
    http.expectOne(`${VERSIONS_URL}/latest`).flush(planVersion());
    await loading;
    store.enter(PROJECT_ID);
  });

  afterEach(() => {
    http.verify();
  });

  async function sent(message: string, answer = preview()): Promise<void> {
    const sending = store.send(message);
    http.expectOne(`${WHAT_IF_URL}/parse`).flush(answer);
    await sending;
  }

  function failedParse(status: number, body: object): Promise<void> {
    const sending = store.send('Asha is on leave');
    http.expectOne(`${WHAT_IF_URL}/parse`).flush(body, { status, statusText: 'Error' });
    return sending;
  }

  describe('sending a message', () => {
    it('shows the message and the preview, and applies nothing', async () => {
      await sent('  Asha is on leave for two weeks  ');

      const [user, card] = store.entries();
      expect(user).toMatchObject({ kind: 'user', text: 'Asha is on leave for two weeks' });
      expect(card).toMatchObject({ kind: 'preview', state: 'open' });
      expect(store.openPreview()?.canApply).toBe(true);
      expect(store.busy()).toBe('idle');
    });

    it('is busy while the model reads', () => {
      void store.send('Asha is on leave');

      expect(store.busy()).toBe('sending');
      http.expectOne(`${WHAT_IF_URL}/parse`).flush(preview());
    });

    it.each(['', '   ', 'x'.repeat(501)])('refuses %j before any call', async (message) => {
      await store.send(message);

      expect(store.fieldError()).toBe(WHAT_IF_FIELD_ERROR);
      expect(store.entries()).toEqual([]);
    });

    it('accepts exactly 500 characters', async () => {
      await sent('x'.repeat(500));

      expect(store.fieldError()).toBeNull();
      expect(store.entries()).toHaveLength(2);
    });

    it('marks the earlier open preview as replaced by the newer one', async () => {
      await sent('first');
      await sent('second');

      const cards = store.entries().filter((entry) => entry.kind === 'preview');
      expect(cards.map((card) => card.state)).toEqual(['replaced', 'open']);
    });

    it('shows a preview with nothing to apply as it is', async () => {
      await sent('hello', preview({ changes: [], canApply: false, impact: null }));

      expect(store.openPreview()?.canApply).toBe(false);
    });

    it('puts a 400 under the input and not in the log', async () => {
      await failedParse(400, { title: 'Bad', status: 400 });

      expect(store.fieldError()).toBe(WHAT_IF_FIELD_ERROR);
      expect(store.entries().map((entry) => entry.kind)).toEqual(['user']);
    });

    it('logs a model failure and asks again with the same message on retry', async () => {
      await failedParse(503, { title: 'Down', status: 503, code: 'WhatIf.LlmUnavailable' });

      const error = store.entries().find((entry) => entry.kind === 'error');
      expect(error?.kind === 'error' && error.error.message).toBe(WHAT_IF_UNAVAILABLE_MESSAGE);

      const retrying = store.retry();
      const request = http.expectOne(`${WHAT_IF_URL}/parse`);
      expect(request.request.body).toEqual({ message: 'Asha is on leave' });
      request.flush(preview());
      await retrying;

      expect(store.entries().some((entry) => entry.kind === 'error')).toBe(false);
      expect(store.openPreview()).not.toBeNull();
    });
  });

  describe('choosing a person', () => {
    it('checks the same changes with the chosen person and updates the card', async () => {
      await sent('Ben is on leave', previewWithQuestion());
      expect(store.openPreview()?.canApply).toBe(false);

      const choosing = store.choose(0, 'chosen-member');
      const request = http.expectOne(`${WHAT_IF_URL}/check`);
      expect(request.request.body).toEqual({
        changes: [expect.objectContaining({ kind: 'leave', memberId: 'chosen-member' })],
      });
      request.flush(preview());
      await choosing;

      expect(store.openPreview()?.canApply).toBe(true);
      expect(store.entries().filter((entry) => entry.kind === 'preview')).toHaveLength(1);
    });

    it('does nothing without an open preview', async () => {
      await store.choose(0, 'x');

      expect(store.entries()).toEqual([]);
    });

    it('logs a failed check and repeats it on retry', async () => {
      await sent('Ben is on leave', previewWithQuestion());

      const choosing = store.choose(0, 'chosen-member');
      http.expectOne(`${WHAT_IF_URL}/check`).flush(null, { status: 0, statusText: 'Unknown' });
      await choosing;
      expect(store.entries().at(-1)?.kind).toBe('error');

      const retrying = store.retry();
      http.expectOne(`${WHAT_IF_URL}/check`).flush(preview());
      await retrying;
      expect(store.openPreview()?.canApply).toBe(true);
    });
  });

  describe('applying', () => {
    it('saves the next version, shows it on the plan and refreshes the list', async () => {
      await sent('Asha is on leave');
      const announced = vi.spyOn(announcer, 'announce');

      const applying = store.apply();
      expect(store.busy()).toBe('applying');
      const request = http.expectOne((candidate) => candidate.url === `${WHAT_IF_URL}/apply`);
      expect(request.request.body).toEqual({ changes: [leaveChange().request] });
      request.flush({ ...planVersion(), versionId: 'new-id', number: 4 });
      const result = await applying;
      http.expectOne(VERSIONS_URL).flush(versionList());

      expect(result).toBe(true);
      expect(plan.plan()?.number).toBe(4);
      const card = store.entries().find((entry) => entry.kind === 'preview');
      expect(card).toMatchObject({ state: 'applied', appliedNumber: 4 });
      expect(store.entries().at(-1)).toMatchObject({
        kind: 'applied',
        number: 4,
        previousNumber: 3,
        previousVersionId: VERSION_ID,
      });
      expect(announced).toHaveBeenCalledWith(expect.stringContaining('Version 4'), 'success');
      expect(store.openPreview()).toBeNull();
    });

    it('refuses a preview that cannot be applied', async () => {
      await sent('hello', preview({ canApply: false }));

      expect(await store.apply()).toBe(false);
    });

    it('marks the card stale and offers a reload when the plan moved on', async () => {
      await sent('Asha is on leave');

      const applying = store.apply();
      http
        .expectOne((candidate) => candidate.url === `${WHAT_IF_URL}/apply`)
        .flush(
          { title: 'Stale', status: 409, code: 'WhatIf.PreviewStale' },
          { status: 409, statusText: 'Conflict' },
        );

      expect(await applying).toBe(false);
      const card = store.entries().find((entry) => entry.kind === 'preview');
      expect(card).toMatchObject({ state: 'stale' });
      const error = store.entries().at(-1);
      expect(error?.kind === 'error' && error.error.action).toBe('reload');
    });

    it('lists the rejected changes and keeps the card open', async () => {
      await sent('Asha is on leave');

      const applying = store.apply();
      http
        .expectOne((candidate) => candidate.url === `${WHAT_IF_URL}/apply`)
        .flush(
          {
            title: 'Rejected',
            status: 400,
            code: 'WhatIf.ChangesRejected',
            rejected: [leaveChange({ status: 'rejected', rejectionReason: 'NotOnPlan' })],
          },
          { status: 400, statusText: 'Bad Request' },
        );
      await applying;

      const error = store.entries().at(-1);
      expect(error?.kind === 'error' && error.error.rejected).toEqual([
        'Asha Rao is not on this plan.',
      ]);
      expect(store.openPreview()).not.toBeNull();
    });

    it('applies again on retry after a network failure', async () => {
      await sent('Asha is on leave');
      const applying = store.apply();
      http
        .expectOne((candidate) => candidate.url === `${WHAT_IF_URL}/apply`)
        .flush(null, { status: 0, statusText: 'Unknown' });
      await applying;

      const retrying = store.retry();
      http
        .expectOne((candidate) => candidate.url === `${WHAT_IF_URL}/apply`)
        .flush({ ...planVersion(), number: 4 });
      await retrying;
      http.expectOne(VERSIONS_URL).flush(versionList());

      expect(plan.plan()?.number).toBe(4);
    });
  });

  describe('discarding', () => {
    it('keeps the card as discarded and makes no call', async () => {
      await sent('Asha is on leave');

      store.discard();

      const card = store.entries().find((entry) => entry.kind === 'preview');
      expect(card).toMatchObject({ state: 'discarded' });
      expect(store.openPreview()).toBeNull();
    });
  });

  describe('the conversation', () => {
    it('is dropped when another project opens', async () => {
      await sent('Asha is on leave');

      store.enter('another-project');

      expect(store.entries()).toEqual([]);
    });

    it('is kept when the same project opens again', async () => {
      await sent('Asha is on leave');

      store.enter(PROJECT_ID);

      expect(store.entries()).toHaveLength(2);
    });

    it('drops an error when the user dismisses it', async () => {
      await failedParse(503, { title: 'Down', status: 503, code: 'WhatIf.LlmUnavailable' });

      store.dismissErrors();

      expect(store.entries().some((entry) => entry.kind === 'error')).toBe(false);
    });

    it('does nothing on retry when nothing failed', async () => {
      await store.retry();

      expect(store.entries()).toEqual([]);
    });
  });
});
