import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { clarifiedRun } from '../testing/clarification.testing';
import { FakeEventSources } from '../testing/fake-event-source.testing';
import { agentText, externalCall, planningRun, RUN_ID } from '../testing/planning.testing';
import { PROJECT_ID } from '../testing/projects.testing';
import { type StartPlanningRunRequest } from '../models/planning.model';
import { DocumentAnnouncer } from './document-announcer.store';
import { EVENT_SOURCE_FACTORY, MAX_RECONNECT_FAILURES } from './document-events.service';
import { PlanningRunStore } from './planning-run.store';

const ENTIRE_POOL: StartPlanningRunRequest = { mode: 'EntirePool', teamIds: [] };
const RUNS_URL = `/api/projects/${PROJECT_ID}/planning-runs`;
const EVENTS_URL = `${RUNS_URL}/${RUN_ID}/events`;

describe('PlanningRunStore', () => {
  let store: PlanningRunStore;
  let http: HttpTestingController;
  let sources: FakeEventSources;
  let announcer: DocumentAnnouncer;

  beforeEach(() => {
    sources = new FakeEventSources();
    TestBed.configureTestingModule({
      providers: [
        PlanningRunStore,
        DocumentAnnouncer,
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: EVENT_SOURCE_FACTORY, useValue: sources.factory },
      ],
    });
    store = TestBed.inject(PlanningRunStore);
    http = TestBed.inject(HttpTestingController);
    announcer = TestBed.inject(DocumentAnnouncer);
  });

  afterEach(() => {
    http.verify();
  });

  /** Lets the store's promises run a few hops, after the test flushed a request. */
  async function settle(): Promise<void> {
    for (let hop = 0; hop < 10; hop++) {
      await Promise.resolve();
    }
  }

  async function loadLatestWith(run = planningRun()): Promise<void> {
    const loading = store.loadLatest(PROJECT_ID);
    http.expectOne(`${RUNS_URL}/latest`).flush(run);
    await loading;
  }

  async function loadEmpty(): Promise<void> {
    const loading = store.loadLatest(PROJECT_ID);
    http.expectOne(`${RUNS_URL}/latest`).flush(null, { status: 404, statusText: 'Not Found' });
    await loading;
  }

  function emit(run = planningRun()): void {
    sources.last().emitRaw(JSON.stringify(run));
  }

  describe('loading the latest run', () => {
    it('shows a Running run and follows it live', async () => {
      await loadLatestWith();

      expect(store.run()).toEqual(planningRun());
      expect(store.loadStatus()).toBe('loaded');
      expect(sources.last().url).toBe(EVENTS_URL);
    });

    it('does not open a stream for a run that waits or ended', async () => {
      await loadLatestWith(planningRun({ status: 'AwaitingBlueprintReview' }));

      expect(store.run()?.status).toBe('AwaitingBlueprintReview');
      expect(sources.opened).toHaveLength(0);
    });

    it('treats 404 as "no run yet", not as an error', async () => {
      const loading = store.loadLatest(PROJECT_ID);
      http
        .expectOne(`${RUNS_URL}/latest`)
        .flush(
          { title: 'Not found', status: 404, code: 'Planning.NoRunYet' },
          { status: 404, statusText: 'Not Found' },
        );
      await loading;

      expect(store.run()).toBeNull();
      expect(store.loadStatus()).toBe('loaded');
    });

    it('reports a failed load so the page can offer Try again', async () => {
      const loading = store.loadLatest(PROJECT_ID);
      http.expectOne(`${RUNS_URL}/latest`).flush(null, { status: 500, statusText: 'Error' });
      await loading;

      expect(store.loadStatus()).toBe('failed');
    });
  });

  describe('external calls', () => {
    const designing = (): ReturnType<typeof planningRun> =>
      planningRun({ stage: 'DesigningBlueprint' });

    it('replaces a call in place when its status changes', async () => {
      await loadLatestWith(designing());

      sources.last().emitExternalCall(externalCall({ callNumber: 1 }));
      sources.last().emitExternalCall(externalCall({ callNumber: 2, target: 'Redis' }));
      sources.last().emitExternalCall(externalCall({ callNumber: 1, status: 'Done' }));

      expect(store.externalCalls().map((call) => [call.callNumber, call.status])).toEqual([
        [1, 'Done'],
        [2, 'Running'],
      ]);
    });

    it('ignores a malformed call', async () => {
      await loadLatestWith(designing());

      sources.last().emitExternalCall('not json');

      expect(store.externalCalls()).toEqual([]);
    });

    it('keeps the calls across snapshots of the same stage', async () => {
      await loadLatestWith(designing());
      sources.last().emitExternalCall(externalCall());

      emit(designing());

      expect(store.externalCalls()).toHaveLength(1);
    });

    it('drops the calls when a snapshot leaves the stage', async () => {
      await loadLatestWith(designing());
      sources.last().emitExternalCall(externalCall());

      emit(planningRun({ stage: 'DecomposingTasks' }));

      expect(store.externalCalls()).toEqual([]);
    });

    it('drops the calls when the run waits for the user', async () => {
      await loadLatestWith(designing());
      sources.last().emitExternalCall(externalCall());

      emit(planningRun({ stage: 'DesigningBlueprint', status: 'AwaitingBlueprintReview' }));

      expect(store.externalCalls()).toEqual([]);
    });

    it('announces a refused call once and no other status', async () => {
      await loadLatestWith(designing());
      announcer.clear();

      sources.last().emitExternalCall(externalCall({ callNumber: 1, status: 'Done' }));
      expect(announcer.message()).toBe('');

      const refused = externalCall({ callNumber: 2, status: 'Refused', refusal: 'UrlNotAllowed' });
      sources.last().emitExternalCall(refused);
      sources.last().emitExternalCall(refused);

      expect(announcer.message()).toBe('External call refused.');
    });
  });

  describe('draft text', () => {
    const decomposing = (): ReturnType<typeof planningRun> =>
      planningRun({ stage: 'DecomposingTasks' });

    it('shows draft lines of the running stage, replaced by line', async () => {
      await loadLatestWith(decomposing());

      sources.last().emitAgentText(agentText({ line: 1, text: 'Set' }));
      sources.last().emitAgentText(agentText({ line: 2, text: 'Write API' }));
      sources.last().emitAgentText(agentText({ line: 1, text: 'Set up CI' }));

      expect(store.draftLines()).toEqual(['Set up CI', 'Write API']);
    });

    it('starts the draft again on a higher attempt', async () => {
      await loadLatestWith(decomposing());

      sources.last().emitAgentText(agentText({ line: 1, text: 'old' }));
      sources.last().emitAgentText(agentText({ attempt: 2, line: 1, text: 'new' }));

      expect(store.draftLines()).toEqual(['new']);
    });

    it('does not show text twice when the same lines come again after a reconnect', async () => {
      await loadLatestWith(decomposing());
      sources.last().emitAgentText(agentText({ line: 1, text: 'A' }));
      sources.last().emitAgentText(agentText({ line: 2, text: 'B' }));

      sources.last().emitError();
      sources.last().emitAgentText(agentText({ line: 1, text: 'A' }));
      sources.last().emitAgentText(agentText({ line: 2, text: 'B' }));

      expect(store.draftLines()).toEqual(['A', 'B']);
    });

    it('keeps the draft across snapshots of the same stage', async () => {
      await loadLatestWith(decomposing());
      sources.last().emitAgentText(agentText());

      emit(planningRun({ stage: 'DecomposingTasks', chunksAnalysed: 4 }));

      expect(store.draftLines()).toEqual(['Set up CI']);
    });

    it('clears the draft when a snapshot leaves the stage', async () => {
      await loadLatestWith(decomposing());
      sources.last().emitAgentText(agentText());

      emit(planningRun({ stage: 'AllocatingCapacity' }));

      expect(store.draftLines()).toEqual([]);
    });

    it('clears the draft when the run ends', async () => {
      await loadLatestWith(decomposing());
      sources.last().emitAgentText(agentText());

      emit(planningRun({ stage: 'DecomposingTasks', status: 'Completed' }));

      expect(store.draftLines()).toEqual([]);
    });

    it('clears the draft and leaves the failure to the inline error when the run fails', async () => {
      await loadLatestWith(decomposing());
      sources.last().emitAgentText(agentText());

      emit(
        planningRun({
          stage: 'DecomposingTasks',
          status: 'Failed',
          failure: { code: 'ModelUnavailable', message: 'The model is not available.' },
        }),
      );

      expect(store.draftLines()).toEqual([]);
      expect(store.run()?.failure?.message).toBe('The model is not available.');
    });

    it('shows no draft of a stage the run is not in', async () => {
      await loadLatestWith();

      sources.last().emitAgentText(agentText());

      expect(store.draftLines()).toEqual([]);
    });

    it('clears the draft when the stream is lost', async () => {
      await loadLatestWith(decomposing());
      sources.last().emitAgentText(agentText());

      sources.last().emitError(true);

      expect(store.draftLines()).toEqual([]);
    });

    it('announces nothing for draft text', async () => {
      await loadLatestWith(decomposing());

      sources.last().emitAgentText(agentText());

      expect(announcer.message()).toBe('');
    });
  });

  describe('following a run', () => {
    it('folds each event into the run and announces the stage change', async () => {
      await loadLatestWith();

      emit(planningRun({ stage: 'DesigningBlueprint', chunksAnalysed: 10 }));

      expect(store.run()?.stage).toBe('DesigningBlueprint');
      expect(announcer.message()).toBe('Designing the technology blueprint.');
    });

    it('announces that the documents need more detail, politely, and closes the stream', async () => {
      await loadLatestWith();

      emit(clarifiedRun());

      expect(store.run()?.clarification?.questions).toHaveLength(2);
      expect(announcer.message()).toBe('Planning stopped: the documents need more detail.');
      expect(sources.last().closed).toBe(true);
    });

    it.each([
      ['DifferentProducts', 'Planning stopped: the documents describe different products.'],
      ['ConflictingDocuments', 'Planning stopped: the documents contradict each other.'],
    ] as const)('announces the %s reason in its own words', async (reason, text) => {
      await loadLatestWith();
      const run = clarifiedRun();

      emit({ ...run, clarification: { summary: 'S', questions: [], reason } });

      expect(announcer.message()).toBe(text);
    });

    it('announces the scope check when a new run starts there', async () => {
      await loadLatestWith();

      emit(planningRun({ runId: 'run-2', stage: 'CheckingScope' }));

      expect(announcer.message()).toBe('Checking the documents describe one product to build.');
    });

    it('never announces chunk counts', async () => {
      await loadLatestWith();

      emit(planningRun({ chunksAnalysed: 7 }));

      expect(announcer.message()).toBe('');
    });

    it('announces when the blueprint is ready and closes the stream', async () => {
      await loadLatestWith();

      emit(planningRun({ status: 'AwaitingBlueprintReview', stage: 'DesigningBlueprint' }));

      expect(store.run()?.status).toBe('AwaitingBlueprintReview');
      expect(announcer.message()).toContain('The blueprint is ready for your review.');
      expect(sources.last().closed).toBe(true);
    });

    it('announces the task stages when a running run enters them', async () => {
      await loadLatestWith();

      emit(planningRun({ stage: 'DecomposingTasks' }));
      expect(announcer.message()).toBe('Breaking the work into tasks.');

      emit(planningRun({ stage: 'AllocatingCapacity' }));
      expect(announcer.message()).toContain('Assigning people within capacity.');

      emit(planningRun({ stage: 'ReviewingRisks' }));
      expect(announcer.message()).toContain('Reviewing gaps and risks.');
    });

    it('announces when the plan is ready and closes the stream', async () => {
      await loadLatestWith();

      emit(planningRun({ status: 'PlanReady', stage: 'AllocatingCapacity' }));

      expect(store.run()?.status).toBe('PlanReady');
      expect(announcer.message()).toContain('Plan version 1 is ready.');
      expect(sources.last().closed).toBe(true);
    });

    it('shows Reconnecting while the browser retries, then Live again', async () => {
      await loadLatestWith();

      sources.last().emitError();
      expect(store.streamState()).toBe('reconnecting');

      emit();
      expect(store.streamState()).toBe('live');
    });

    it('says the progress is lost after the maximum number of failures', async () => {
      await loadLatestWith();

      for (let attempt = 0; attempt < MAX_RECONNECT_FAILURES; attempt++) {
        sources.last().emitError();
      }

      expect(store.streamState()).toBe('lost');
      expect(announcer.message()).toBe('Live progress lost.');
    });

    it('closes the stream when the store is destroyed', async () => {
      await loadLatestWith();

      TestBed.resetTestingModule();

      expect(sources.last().closed).toBe(true);
    });
  });

  describe('starting a run', () => {
    beforeEach(async () => {
      await loadEmpty();
    });

    it('posts, reads the new run and follows it', async () => {
      const request: StartPlanningRunRequest = { mode: 'Teams', teamIds: ['t-1'] };
      const starting = store.startRun(request);
      expect(store.busy()).toBe('starting');
      const post = http.expectOne({ method: 'POST', url: RUNS_URL });
      expect(post.request.body).toEqual(request);
      post.flush({ runId: RUN_ID });
      await settle();
      http.expectOne(`${RUNS_URL}/${RUN_ID}`).flush(planningRun({ chunkTotal: 0 }));
      await starting;

      expect(store.run()?.runId).toBe(RUN_ID);
      expect(store.busy()).toBeNull();
      expect(sources.last().url).toBe(EVENTS_URL);
      expect(announcer.message()).toBe('Analysing documents.');
    });

    it('shows the API message for 422 (no ready documents)', async () => {
      const starting = store.startRun(ENTIRE_POOL);
      http
        .expectOne(RUNS_URL)
        .flush(
          { title: 'Unprocessable', status: 422, detail: 'Add a ready document first.' },
          { status: 422, statusText: 'Unprocessable Entity' },
        );
      await starting;

      expect(store.error()).toBe('Add a ready document first.');
      expect(store.busy()).toBeNull();
    });

    it('shows the API message for 409 and reloads the latest run', async () => {
      const starting = store.startRun(ENTIRE_POOL);
      http
        .expectOne(RUNS_URL)
        .flush(
          { title: 'Conflict', status: 409, detail: 'A run is already active.' },
          { status: 409, statusText: 'Conflict' },
        );
      await settle();

      expect(store.busy()).toBe('starting');

      http.expectOne(`${RUNS_URL}/latest`).flush(planningRun());
      await starting;

      expect(store.busy()).toBeNull();
      expect(store.error()).toBe('A run is already active.');
      expect(store.run()?.runId).toBe(RUN_ID);
    });

    it('says the project is gone for 404', async () => {
      const starting = store.startRun(ENTIRE_POOL);
      http.expectOne(RUNS_URL).flush(null, { status: 404, statusText: 'Not Found' });
      await starting;

      expect(store.error()).toBe('This project no longer exists.');
      expect(store.projectGone()).toBe(true);
    });

    it('forgets that the project was gone when a start is tried again', async () => {
      const first = store.startRun(ENTIRE_POOL);
      http.expectOne(RUNS_URL).flush(null, { status: 404, statusText: 'Not Found' });
      await first;

      const second = store.startRun(ENTIRE_POOL);

      expect(store.projectGone()).toBe(false);
      http.expectOne(RUNS_URL).error(new ProgressEvent('error'));
      await second;
    });

    it('asks to try again when the network fails', async () => {
      const starting = store.startRun(ENTIRE_POOL);
      http.expectOne(RUNS_URL).error(new ProgressEvent('error'));
      await starting;

      expect(store.error()).toBe('Could not start planning. Try again.');
      expect(store.startErrorInDialog()).toBe(true);
    });

    it('keeps a refused scope in the dialog with the API message (400)', async () => {
      const starting = store.startRun({ mode: 'Teams', teamIds: [] });
      http.expectOne(RUNS_URL).flush(
        {
          title: 'Validation failed',
          status: 400,
          errors: { teamIds: ['Pick at least one team.'] },
        },
        { status: 400, statusText: 'Bad Request' },
      );
      await starting;

      expect(store.error()).toBe('Pick at least one team.');
      expect(store.startErrorInDialog()).toBe(true);
    });

    it('keeps a scope without members in the dialog (422 ScopeHasNoMembers)', async () => {
      const starting = store.startRun({ mode: 'Teams', teamIds: ['t-1'] });
      http.expectOne(RUNS_URL).flush(
        {
          title: 'Unprocessable',
          status: 422,
          detail: 'The chosen teams have no members.',
          code: 'Planning.ScopeHasNoMembers',
        },
        { status: 422, statusText: 'Unprocessable Entity' },
      );
      await starting;

      expect(store.error()).toBe('The chosen teams have no members.');
      expect(store.startErrorInDialog()).toBe(true);
    });

    it('does not keep the dialog open when there is no ready document (422)', async () => {
      const starting = store.startRun(ENTIRE_POOL);
      http
        .expectOne(RUNS_URL)
        .flush(
          { title: 'Unprocessable', status: 422, detail: 'Add a ready document first.' },
          { status: 422, statusText: 'Unprocessable Entity' },
        );
      await starting;

      expect(store.error()).toBe('Add a ready document first.');
      expect(store.startErrorInDialog()).toBe(false);
    });
  });

  describe('retrying a failed run', () => {
    async function loadFailed(): Promise<void> {
      await loadLatestWith(
        planningRun({
          status: 'Failed',
          canRetry: true,
          failure: { code: 'ChunksNotAnalysed', message: '2 of 10 chunks could not be analysed.' },
        }),
      );
    }

    it('posts the retry, reads the run and reconnects the stream', async () => {
      await loadFailed();

      const retrying = store.retry();
      expect(store.busy()).toBe('retrying');
      http
        .expectOne({ method: 'POST', url: `${RUNS_URL}/${RUN_ID}/retry` })
        .flush({ runId: RUN_ID });
      await settle();
      http.expectOne(`${RUNS_URL}/${RUN_ID}`).flush(planningRun());
      await retrying;

      expect(store.run()?.status).toBe('Running');
      expect(sources.last().url).toBe(EVENTS_URL);
    });

    it('replaces Retry by a new run when the API says it cannot be resumed', async () => {
      await loadFailed();

      const retrying = store.retry();
      http.expectOne(`${RUNS_URL}/${RUN_ID}/retry`).flush(
        {
          title: 'Conflict',
          status: 409,
          detail: 'This run cannot be resumed. Start a new run.',
          code: 'Planning.RunNotResumable',
        },
        { status: 409, statusText: 'Conflict' },
      );
      await retrying;

      expect(store.notResumable()).toBe(true);
      expect(store.error()).toBe('This run cannot be resumed. Start a new run.');
    });

    it.each(['Planning.RunNotFailed', 'Planning.RunAlreadyActive'])(
      'shows the API message for %s and reloads the latest run',
      async (code) => {
        await loadFailed();

        const retrying = store.retry();
        http
          .expectOne(`${RUNS_URL}/${RUN_ID}/retry`)
          .flush(
            { title: 'Conflict', status: 409, detail: 'Not in a state to retry.', code },
            { status: 409, statusText: 'Conflict' },
          );
        await settle();
        http.expectOne(`${RUNS_URL}/latest`).flush(planningRun());
        await retrying;

        expect(store.error()).toBe('Not in a state to retry.');
        expect(store.notResumable()).toBe(false);
        expect(store.run()?.status).toBe('Running');
      },
    );

    it('goes back to the empty state for 404', async () => {
      await loadFailed();

      const retrying = store.retry();
      http
        .expectOne(`${RUNS_URL}/${RUN_ID}/retry`)
        .flush(null, { status: 404, statusText: 'Not Found' });
      await retrying;

      expect(store.run()).toBeNull();
      expect(store.error()).toBe('The planning run no longer exists.');
    });

    it('asks to try again when the network fails', async () => {
      await loadFailed();

      const retrying = store.retry();
      http.expectOne(`${RUNS_URL}/${RUN_ID}/retry`).error(new ProgressEvent('error'));
      await retrying;

      expect(store.error()).toBe('Could not retry. Try again.');
    });
  });

  describe('refreshing the status', () => {
    it('reads the run again and reopens the stream', async () => {
      await loadLatestWith();
      sources.last().emitError(true);

      const refreshing = store.refreshStatus();
      expect(store.busy()).toBe('refreshing');
      http.expectOne(`${RUNS_URL}/${RUN_ID}`).flush(planningRun({ chunksAnalysed: 8 }));
      await refreshing;

      expect(store.run()?.chunksAnalysed).toBe(8);
      expect(store.streamState()).toBe('live');
      expect(sources.opened).toHaveLength(2);
    });

    it('goes back to the empty state when the run is gone', async () => {
      await loadLatestWith();

      const refreshing = store.refreshStatus();
      http.expectOne(`${RUNS_URL}/${RUN_ID}`).flush(null, { status: 404, statusText: 'Not Found' });
      await refreshing;

      expect(store.run()).toBeNull();
      expect(store.error()).toBe('The planning run no longer exists.');
    });

    it('says so when the status cannot be read', async () => {
      await loadLatestWith();

      const refreshing = store.refreshStatus();
      http.expectOne(`${RUNS_URL}/${RUN_ID}`).flush(null, { status: 500, statusText: 'Error' });
      await refreshing;

      expect(store.error()).toBe('Could not get the status. Try again.');
      expect(store.run()?.runId).toBe(RUN_ID);
    });
  });

  describe('after a blueprint decision', () => {
    it('reads the run as the API now has it and follows it', async () => {
      await loadLatestWith(planningRun({ status: 'AwaitingBlueprintReview' }));

      const following = store.followAfterDecision(RUN_ID);
      http.expectOne(`${RUNS_URL}/${RUN_ID}`).flush(planningRun({ stage: 'ApplyingDecision' }));

      expect(await following).toBe(true);
      expect(store.run()?.stage).toBe('ApplyingDecision');
      expect(sources.last().url).toBe(EVENTS_URL);
    });

    it('returns false when the run cannot be read', async () => {
      await loadLatestWith(planningRun({ status: 'AwaitingBlueprintReview' }));
      const following = store.followAfterDecision(RUN_ID);
      http.expectOne(`${RUNS_URL}/${RUN_ID}`).flush(null, { status: 500, statusText: 'Error' });

      expect(await following).toBe(false);
    });
  });
});
