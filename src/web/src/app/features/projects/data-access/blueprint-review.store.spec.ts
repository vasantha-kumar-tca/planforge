import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { type ChoiceSwap } from '../models/planning.model';
import { FakeEventSources } from '../testing/fake-event-source.testing';
import {
  blueprint,
  databaseChoice,
  planningRun,
  RUN_ID,
  techChoice,
} from '../testing/planning.testing';
import { PROJECT_ID } from '../testing/projects.testing';
import { BlueprintReviewStore } from './blueprint-review.store';
import { DocumentAnnouncer } from './document-announcer.store';
import { EVENT_SOURCE_FACTORY } from './document-events.service';
import { PlanningRunStore } from './planning-run.store';

const RUNS_URL = `/api/projects/${PROJECT_ID}/planning-runs`;
const DECISION_URL = `${RUNS_URL}/${RUN_ID}/blueprint-decision`;

const hostingSwap: ChoiceSwap = {
  layer: 'Hosting',
  technology: 'AWS',
  skillName: 'AWS',
  mandatedSwapConfirmed: true,
};
const databaseSwap: ChoiceSwap = {
  layer: 'Database',
  technology: 'MongoDB',
  skillName: 'MongoDB',
  mandatedSwapConfirmed: false,
};

describe('BlueprintReviewStore', () => {
  let store: BlueprintReviewStore;
  let planning: PlanningRunStore;
  let http: HttpTestingController;
  let announcer: DocumentAnnouncer;
  let sources: FakeEventSources;

  beforeEach(() => {
    sources = new FakeEventSources();
    TestBed.configureTestingModule({
      providers: [
        BlueprintReviewStore,
        PlanningRunStore,
        DocumentAnnouncer,
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: EVENT_SOURCE_FACTORY, useValue: sources.factory },
      ],
    });
    store = TestBed.inject(BlueprintReviewStore);
    planning = TestBed.inject(PlanningRunStore);
    http = TestBed.inject(HttpTestingController);
    announcer = TestBed.inject(DocumentAnnouncer);
  });

  afterEach(() => {
    http.verify();
  });

  async function settle(): Promise<void> {
    for (let hop = 0; hop < 10; hop++) {
      await Promise.resolve();
    }
  }

  async function loaded(): Promise<void> {
    const loadingRun = planning.loadLatest(PROJECT_ID);
    http.expectOne(`${RUNS_URL}/latest`).flush(planningRun({ status: 'AwaitingBlueprintReview' }));
    await loadingRun;
    const loading = store.load(PROJECT_ID, RUN_ID);
    http.expectOne(`${RUNS_URL}/${RUN_ID}/blueprint`).flush(blueprint());
    await loading;
  }

  async function approveFailingWith(status: number, body: object | null): Promise<void> {
    await loaded();
    const approving = store.approve();
    http.expectOne(DECISION_URL).flush(body, { status, statusText: 'Error' });
    await approving;
  }

  describe('loading the blueprint', () => {
    it('keeps the choices in the API order', async () => {
      await loaded();

      expect(store.loadStatus()).toBe('loaded');
      expect(store.blueprint()?.choices.map((choice) => choice.layer)).toEqual([
        'Hosting',
        'Database',
      ]);
    });

    it('shows the API message when there is no blueprint yet (409)', async () => {
      const loading = store.load(PROJECT_ID, RUN_ID);
      http
        .expectOne(`${RUNS_URL}/${RUN_ID}/blueprint`)
        .flush(
          { title: 'Conflict', status: 409, detail: 'The blueprint is not ready.' },
          { status: 409, statusText: 'Conflict' },
        );
      await loading;

      expect(store.loadStatus()).toBe('failed');
      expect(store.loadError()).toBe('The blueprint is not ready.');
    });

    it('uses a generic message when the API did not answer', async () => {
      const loading = store.load(PROJECT_ID, RUN_ID);
      http
        .expectOne(`${RUNS_URL}/${RUN_ID}/blueprint`)
        .flush(null, { status: 500, statusText: 'Error' });
      await loading;

      expect(store.loadError()).toContain('did not respond');
    });

    it('drops the answer for a run the user has left', async () => {
      const loading = store.load(PROJECT_ID, RUN_ID);
      store.reset();
      http.expectOne(`${RUNS_URL}/${RUN_ID}/blueprint`).flush(blueprint());
      await loading;

      expect(store.blueprint()).toBeNull();
      expect(store.loadStatus()).toBe('idle');
    });
  });

  describe('the draft of swaps', () => {
    it('keeps one swap per layer and counts them', () => {
      store.swapChoice(hostingSwap);
      store.swapChoice({ ...hostingSwap, technology: 'GCP' });
      store.swapChoice(databaseSwap);

      expect(store.swaps().map((swap) => swap.technology)).toEqual(['GCP', 'MongoDB']);
      expect(store.swapCount()).toBe(2);
    });

    it('announces the saved swap and the pending count', () => {
      store.swapChoice(hostingSwap);

      expect(announcer.message()).toBe('Swap saved for Hosting. 1 swap pending.');
    });

    it('removes a swap and announces it', () => {
      store.swapChoice(hostingSwap);
      store.undoSwap('Hosting');

      expect(store.swaps()).toEqual([]);
      expect(announcer.message()).toContain('Swap undone for Hosting.');
    });

    it('is dropped when the blueprint is refreshed', async () => {
      await loaded();
      store.swapChoice(hostingSwap);

      const refreshing = store.refresh();
      http.expectOne(`${RUNS_URL}/${RUN_ID}/blueprint`).flush(blueprint());
      await refreshing;

      expect(store.swaps()).toEqual([]);
    });
  });

  describe('approving', () => {
    it('sends the swaps, then follows the run and stays busy until the review ends', async () => {
      await loaded();
      store.swapChoice(hostingSwap);

      const approving = store.approve();
      expect(store.approving()).toBe(true);
      const decision = http.expectOne(DECISION_URL);
      expect(decision.request.method).toBe('POST');
      expect(decision.request.body).toEqual({ swaps: [hostingSwap] });
      decision.flush({ runId: RUN_ID });
      await settle();
      http.expectOne(`${RUNS_URL}/${RUN_ID}`).flush(planningRun({ stage: 'ApplyingDecision' }));
      await approving;

      expect(planning.run()?.stage).toBe('ApplyingDecision');
      expect(sources.last().url).toBe(`${RUNS_URL}/${RUN_ID}/events`);
      expect(store.approving()).toBe(true);
    });

    it('sends an empty list when nothing was swapped', async () => {
      await loaded();

      const approving = store.approve();
      const decision = http.expectOne(DECISION_URL);
      expect(decision.request.body).toEqual({ swaps: [] });
      decision.flush(null, { status: 500, statusText: 'Error' });
      await approving;
    });

    it('shows the API message for an unconfirmed Mandated swap and keeps the draft', async () => {
      await loaded();
      store.swapChoice(hostingSwap);
      const approving = store.approve();
      http.expectOne(DECISION_URL).flush(
        {
          title: 'Bad request',
          status: 400,
          detail: 'Confirm replacing the Mandated choice.',
          code: 'Planning.MandatedSwapNotConfirmed',
        },
        { status: 400, statusText: 'Bad Request' },
      );
      await approving;

      expect(store.approveError()).toBe('Confirm replacing the Mandated choice.');
      expect(store.approving()).toBe(false);
      expect(store.swaps()).toEqual([hostingSwap]);
    });

    it('asks for a refresh when a layer no longer exists', async () => {
      await approveFailingWith(400, {
        title: 'Bad request',
        status: 400,
        detail: 'No layer Cache.',
        code: 'Planning.UnknownBlueprintLayer',
      });

      expect(store.approveError()).toBe(
        'The blueprint changed. Refresh it and review again. No layer Cache.',
      );
      expect(store.needsRefresh()).toBe(true);
    });

    it('shows the validation message of the swap fields', async () => {
      await approveFailingWith(400, {
        title: 'Validation',
        status: 400,
        errors: { technology: ['Technology must be 1 to 100 characters.'] },
      });

      expect(store.approveError()).toBe('Technology must be 1 to 100 characters.');
      expect(store.needsRefresh()).toBe(false);
    });

    it.each(['Planning.RunNotAwaitingReview', 'Planning.RunAlreadyActive'])(
      'shows the API message for %s and reloads the latest run',
      async (code) => {
        await approveFailingWith(409, {
          title: 'Conflict',
          status: 409,
          detail: 'The run moved on.',
          code,
        });
        http.expectOne(`${RUNS_URL}/latest`).flush(planningRun({ status: 'BlueprintApproved' }));
        await settle();

        expect(store.approveError()).toBe('The run moved on.');
        expect(planning.run()?.status).toBe('BlueprintApproved');
      },
    );

    it('sends the run back to the empty state for 404', async () => {
      await approveFailingWith(404, null);

      expect(planning.run()).toBeNull();
      expect(planning.error()).toBe('The planning run no longer exists.');
    });

    it('keeps the swaps and asks to try again when the network fails', async () => {
      await loaded();
      store.swapChoice(databaseSwap);
      const approving = store.approve();
      http.expectOne(DECISION_URL).error(new ProgressEvent('error'));
      await approving;

      expect(store.approveError()).toBe(
        'Could not approve the blueprint. Your swaps are still here. Try again.',
      );
      expect(store.swaps()).toEqual([databaseSwap]);
      expect(store.approving()).toBe(false);
    });

    it('says so when the accepted run cannot be read', async () => {
      await loaded();
      const approving = store.approve();
      http.expectOne(DECISION_URL).flush({ runId: RUN_ID });
      await settle();
      http.expectOne(`${RUNS_URL}/${RUN_ID}`).flush(null, { status: 500, statusText: 'Error' });
      await approving;

      expect(store.approving()).toBe(false);
      expect(store.approveError()).toBe('Could not get the status. Try again.');
    });
  });
  describe('review marks and open items', () => {
    async function loadedWithGap(): Promise<void> {
      const loadingRun = planning.loadLatest(PROJECT_ID);
      http
        .expectOne(`${RUNS_URL}/latest`)
        .flush(planningRun({ status: 'AwaitingBlueprintReview' }));
      await loadingRun;
      const loading = store.load(PROJECT_ID, RUN_ID);
      http
        .expectOne(`${RUNS_URL}/${RUN_ID}/blueprint`)
        .flush(blueprint([techChoice({ potentialGap: true }), databaseChoice()]));
      await loading;
    }

    it('starts with nothing reviewed and every row open', async () => {
      await loaded();

      expect(store.reviewedCount()).toBe(0);
      expect(store.openItems().unreviewed.map((choice) => choice.layer)).toEqual([
        'Hosting',
        'Database',
      ]);
      expect(store.openItems().swaps).toEqual([]);
    });

    it('marks a layer, takes the mark back and announces the count', async () => {
      await loaded();

      store.toggleReviewed('Hosting');
      expect(store.reviewedLayers()).toEqual(['Hosting']);
      expect(announcer.message()).toBe('1 of 2 reviewed.');

      announcer.clear();
      store.toggleReviewed('Hosting');
      expect(store.reviewedCount()).toBe(0);
      expect(announcer.message()).toBe('0 of 2 reviewed.');
    });

    it('lists the gaps that are not swapped away', async () => {
      await loadedWithGap();
      expect(store.openItems().gaps.map((choice) => choice.layer)).toEqual(['Hosting']);

      store.swapChoice(hostingSwap);

      expect(store.openItems().gaps).toEqual([]);
      expect(store.openItems().swaps).toEqual([
        { layer: 'Hosting', from: 'Azure App Service', to: 'AWS' },
      ]);
    });

    it('drops the marks when the blueprint is read again or reset', async () => {
      await loaded();
      store.toggleReviewed('Database');

      const refreshing = store.refresh();
      http.expectOne(`${RUNS_URL}/${RUN_ID}/blueprint`).flush(blueprint());
      await refreshing;
      expect(store.reviewedCount()).toBe(0);

      store.toggleReviewed('Database');
      store.reset();
      expect(store.reviewedCount()).toBe(0);
    });
  });
});
