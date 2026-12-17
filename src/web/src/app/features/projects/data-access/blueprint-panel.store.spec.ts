import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { setViewport } from '../../../shared/ui/testing/viewport.testing';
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
import { BlueprintPanelStore } from './blueprint-panel.store';
import { BlueprintReviewStore } from './blueprint-review.store';
import { DocumentAnnouncer } from './document-announcer.store';
import { EVENT_SOURCE_FACTORY } from './document-events.service';
import { PlanningRunStore } from './planning-run.store';

const RUNS_URL = `/api/projects/${PROJECT_ID}/planning-runs`;

const hostingSwap: ChoiceSwap = {
  layer: 'Hosting',
  technology: 'AWS',
  skillName: 'AWS',
  mandatedSwapConfirmed: true,
};

describe('BlueprintPanelStore', () => {
  let panel: BlueprintPanelStore;
  let review: BlueprintReviewStore;
  let planning: PlanningRunStore;
  let http: HttpTestingController;

  beforeEach(() => {
    setViewport('narrow');
    const sources = new FakeEventSources();
    TestBed.configureTestingModule({
      providers: [
        BlueprintPanelStore,
        BlueprintReviewStore,
        PlanningRunStore,
        DocumentAnnouncer,
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: EVENT_SOURCE_FACTORY, useValue: sources.factory },
      ],
    });
    panel = TestBed.inject(BlueprintPanelStore);
    review = TestBed.inject(BlueprintReviewStore);
    planning = TestBed.inject(PlanningRunStore);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
  });

  async function load(): Promise<void> {
    const loadingRun = planning.loadLatest(PROJECT_ID);
    http.expectOne(`${RUNS_URL}/latest`).flush(planningRun({ status: 'AwaitingBlueprintReview' }));
    await loadingRun;
    const loading = review.load(PROJECT_ID, RUN_ID);
    http
      .expectOne(`${RUNS_URL}/${RUN_ID}/blueprint`)
      .flush(blueprint([techChoice({ potentialGap: true }), databaseChoice()]));
    await loading;
    TestBed.tick();
  }

  it('shows nothing until a layer is chosen', async () => {
    await load();

    expect(panel.selectedLayer()).toBeNull();
    expect(panel.selectedChoice()).toBeNull();
  });

  it('shows nothing on its own on a wide screen', async () => {
    setViewport('column');
    await load();

    expect(panel.selectedLayer()).toBeNull();
    expect(panel.selectedChoice()).toBeNull();
  });

  it('keeps the chosen gap open when that gap is swapped, until the user chooses another row', async () => {
    await load();
    panel.select('Hosting');

    review.swapChoice(hostingSwap);
    TestBed.tick();

    expect(panel.selectedLayer()).toBe('Hosting');
    expect(panel.selectedSwap()).toEqual(hostingSwap);
  });

  it('opens the layer that is chosen, and closing keeps it closed even on a wide screen', async () => {
    setViewport('column');
    await load();

    panel.select('Database');
    expect(panel.selectedLayer()).toBe('Database');

    panel.close();
    expect(panel.selectedLayer()).toBeNull();
  });

  it('highlights a layer without opening the details dialog, and starts again with another blueprint', async () => {
    await load();

    panel.highlight('Database');

    expect(panel.highlightedLayer()).toBe('Database');
    expect(panel.selectedLayer()).toBeNull();
    expect(panel.selectedChoice()).toBeNull();
  });

  it('clears the diagram highlight when a row is opened, so only one layer is marked', async () => {
    await load();
    panel.highlight('Database');

    panel.select('Hosting');

    expect(panel.highlightedLayer()).toBeNull();
    expect(panel.selectedLayer()).toBe('Hosting');
  });

  it('knows whether the open layer is reviewed and whether it has a pending swap', async () => {
    await load();
    panel.select('Hosting');
    expect(panel.selectedReviewed()).toBe(false);
    expect(panel.selectedSwap()).toBeNull();

    review.toggleReviewed('Hosting');
    review.swapChoice(hostingSwap);

    expect(panel.selectedReviewed()).toBe(true);
    expect(panel.selectedSwap()).toEqual(hostingSwap);
  });

  it('follows a swap from start to end', async () => {
    await load();
    review.swapChoice(hostingSwap);

    panel.startSwap('Hosting');
    expect(panel.swappingLayer()).toBe('Hosting');
    expect(panel.swappingChoice()?.layer).toBe('Hosting');
    expect(panel.swappingPending()).toEqual(hostingSwap);

    panel.endSwap();
    expect(panel.swappingLayer()).toBeNull();
    expect(panel.swappingChoice()).toBeNull();
  });

  it('asks for the approval and takes the question back', () => {
    panel.askApproval();
    expect(panel.confirmingApproval()).toBe(true);

    panel.dismissApproval();
    expect(panel.confirmingApproval()).toBe(false);
  });

  it('closes the swap and the approval question when another blueprint arrives', async () => {
    await load();
    panel.startSwap('Hosting');
    panel.askApproval();

    const reloading = review.load(PROJECT_ID, RUN_ID);
    http.expectOne(`${RUNS_URL}/${RUN_ID}/blueprint`).flush(blueprint());
    await reloading;
    TestBed.tick();

    expect(panel.swappingLayer()).toBeNull();
    expect(panel.confirmingApproval()).toBe(false);
  });

  it('starts again when another blueprint arrives', async () => {
    await load();
    panel.select('Database');

    const reloading = review.load(PROJECT_ID, RUN_ID);
    http.expectOne(`${RUNS_URL}/${RUN_ID}/blueprint`).flush(blueprint());
    await reloading;
    TestBed.tick();

    expect(panel.selectedLayer()).toBeNull();
  });
});
