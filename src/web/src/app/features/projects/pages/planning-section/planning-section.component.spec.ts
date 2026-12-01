import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { DocumentAnnouncer } from '../../data-access/document-announcer.store';
import { EVENT_SOURCE_FACTORY } from '../../data-access/document-events.service';
import { type PlanningRun } from '../../models/planning.model';
import { FakeEventSources } from '../../testing/fake-event-source.testing';
import { blueprint, planningRun, RUN_ID } from '../../testing/planning.testing';
import { PROJECT_ID } from '../../testing/projects.testing';
import { PlanningSectionComponent } from './planning-section.component';

const RUNS_URL = `/api/projects/${PROJECT_ID}/planning-runs`;
const RUN_URL = `${RUNS_URL}/${RUN_ID}`;
const SERVER_ERROR = { status: 500, statusText: 'Server Error' };
const NOT_FOUND = { status: 404, statusText: 'Not Found' };

describe('PlanningSectionComponent', () => {
  let fixture: ComponentFixture<PlanningSectionComponent>;
  let http: HttpTestingController;
  let sources: FakeEventSources;
  let root: HTMLElement;

  beforeEach(() => {
    sources = new FakeEventSources();
    TestBed.configureTestingModule({
      providers: [
        DocumentAnnouncer,
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: EVENT_SOURCE_FACTORY, useValue: sources.factory },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
    root.remove();
  });

  async function settle(): Promise<void> {
    for (let hop = 0; hop < 10; hop++) {
      await Promise.resolve();
    }
    await fixture.whenStable();
  }

  /** Opens the section and answers `GET latest`: a run, or `null` for "no run yet". */
  async function open(latest: PlanningRun | null, hasReadyDocuments = true): Promise<void> {
    fixture = TestBed.createComponent(PlanningSectionComponent);
    fixture.componentRef.setInput('projectId', PROJECT_ID);
    fixture.componentRef.setInput('hasReadyDocuments', hasReadyDocuments);
    root = fixture.nativeElement as HTMLElement;
    document.body.append(root);
    fixture.detectChanges();
    const request = http.expectOne(`${RUNS_URL}/latest`);
    if (latest === null) {
      request.flush(null, NOT_FOUND);
    } else {
      request.flush(latest);
    }
    await settle();
  }

  async function openAwaitingReview(): Promise<void> {
    await open(planningRun({ status: 'AwaitingBlueprintReview' }));
    http.expectOne(`${RUN_URL}/blueprint`).flush(blueprint());
    await settle();
  }

  function button(label: string): HTMLButtonElement {
    const match = Array.from(root.querySelectorAll('button')).find((candidate) =>
      candidate.textContent.includes(label),
    );
    if (match === undefined) {
      throw new Error(`No button "${label}".`);
    }
    return match;
  }

  async function click(label: string): Promise<void> {
    button(label).click();
    await settle();
  }

  function heading(level: string): string {
    return requireElement(root, level, HTMLElement).textContent.trim();
  }

  describe('before any run', () => {
    it('offers Start planning when the project has no run (404)', async () => {
      await open(null);

      expect(heading('h2')).toBe('Planning');
      expect(heading('h3')).toBe('No planning run yet');
      expect(button('Start planning').getAttribute('aria-disabled')).toBeNull();
    });

    it('explains that planning needs a ready document', async () => {
      await open(null, false);

      expect(root.textContent).toContain('Planning needs at least one ready document.');
      expect(button('Start planning').getAttribute('aria-disabled')).toBeNull();
    });

    it('shows a retryable error when the run cannot be loaded', async () => {
      fixture = TestBed.createComponent(PlanningSectionComponent);
      fixture.componentRef.setInput('projectId', PROJECT_ID);
      fixture.componentRef.setInput('hasReadyDocuments', true);
      root = fixture.nativeElement as HTMLElement;
      document.body.append(root);
      fixture.detectChanges();
      http.expectOne(`${RUNS_URL}/latest`).flush(null, SERVER_ERROR);
      await settle();

      expect(heading('h3')).toBe('Could not load planning');

      await click('Try again');
      http.expectOne(`${RUNS_URL}/latest`).flush(null, NOT_FOUND);
      await settle();

      expect(heading('h3')).toBe('No planning run yet');
    });

    it('starts a run, shows it running and moves focus to its heading', async () => {
      await open(null);

      button('Start planning').click();
      http
        .expectOne({ method: 'POST', url: RUNS_URL })
        .flush({ runId: RUN_ID }, { status: 202, statusText: 'Accepted' });
      await settle();
      http.expectOne(RUN_URL).flush(planningRun());
      await settle();

      const title = requireElement(root, 'h3', HTMLElement);
      expect(title.textContent.trim()).toBe('Planning is running');
      expect(document.activeElement).toBe(title);
      expect(sources.last().url).toBe(`${RUN_URL}/events`);
    });

    it('shows the API message and stays on Start planning when starting is refused', async () => {
      await open(null);

      button('Start planning').click();
      http
        .expectOne({ method: 'POST', url: RUNS_URL })
        .flush(
          { title: 'Unprocessable', status: 422, detail: 'There is no ready document.' },
          { status: 422, statusText: 'Unprocessable' },
        );
      await settle();

      expect(root.querySelector('[role="alert"]')?.textContent).toContain(
        'There is no ready document.',
      );
      expect(heading('h3')).toBe('No planning run yet');
    });
  });

  describe('while the run is going', () => {
    it('shows the progress of the latest run and moves on to the review when the stream says so', async () => {
      await open(planningRun());

      sources.last().emitRaw(JSON.stringify(planningRun({ chunksAnalysed: 6 })));
      await settle();
      expect(root.textContent).toContain('6 of 10 parts');

      sources.last().emitRaw(JSON.stringify(planningRun({ status: 'AwaitingBlueprintReview' })));
      await settle();
      http.expectOne(`${RUN_URL}/blueprint`).flush(blueprint());
      await settle();

      expect(heading('h3')).toBe('Review the technology blueprint');
    });
  });

  describe('when the run failed', () => {
    const failed = planningRun({
      status: 'Failed',
      canRetry: true,
      failure: { code: 'LlmUnavailable', message: 'The model did not answer.' },
    });

    it('retries the run and follows it again', async () => {
      await open(failed);

      expect(root.textContent).toContain('The model did not answer.');
      await click('Retry');
      http
        .expectOne({ method: 'POST', url: `${RUN_URL}/retry` })
        .flush({ runId: RUN_ID }, { status: 202, statusText: 'Accepted' });
      await settle();
      http.expectOne(RUN_URL).flush(planningRun());
      await settle();

      expect(heading('h3')).toBe('Planning is running');
      expect(sources.last().url).toBe(`${RUN_URL}/events`);
    });

    it('offers Start new run instead of Retry once the API says the run cannot be resumed', async () => {
      await open(failed);

      await click('Retry');
      http.expectOne({ method: 'POST', url: `${RUN_URL}/retry` }).flush(
        {
          title: 'Conflict',
          status: 409,
          detail: 'Not resumable.',
          code: 'Planning.RunNotResumable',
        },
        { status: 409, statusText: 'Conflict' },
      );
      await settle();

      expect(root.textContent).toContain('This run cannot be resumed. Start a new run.');
      expect(() => button('Retry')).toThrow();
      expect(button('Start new run')).toBeDefined();
    });
  });

  describe('reviewing the blueprint', () => {
    it('shows the choices and swaps one without a dialog for a non-Mandated choice', async () => {
      await openAwaitingReview();

      expect(heading('h3')).toBe('Review the technology blueprint');
      await click('Swap Database');
      const fields = Array.from(
        root.querySelectorAll<HTMLInputElement>('rm-swap-choice-dialog input'),
      );
      for (const [index, value] of ['MongoDB', 'MongoDB'].entries()) {
        const field = fields.at(index);
        if (field !== undefined) {
          field.value = value;
          field.dispatchEvent(new Event('input'));
        }
      }
      await click('Save swap');

      expect(root.textContent).toContain('1 swap pending');
      expect(root.textContent).toContain('Your choice');
    });

    it('sends the swaps, then shows the run applying the decision with focus on its heading', async () => {
      await openAwaitingReview();

      await click('Approve blueprint');
      const decision = http.expectOne({ method: 'POST', url: `${RUN_URL}/blueprint-decision` });
      expect(decision.request.body).toEqual({ swaps: [] });
      decision.flush({ runId: RUN_ID }, { status: 202, statusText: 'Accepted' });
      await settle();
      http.expectOne(RUN_URL).flush(planningRun({ stage: 'ApplyingDecision' }));
      await settle();

      const title = requireElement(root, 'h3', HTMLElement);
      expect(title.textContent.trim()).toBe('Applying your decision…');
      expect(document.activeElement).toBe(title);
    });

    it('shows the API message and keeps the review when approving fails', async () => {
      await openAwaitingReview();

      await click('Approve blueprint');
      http.expectOne(`${RUN_URL}/blueprint-decision`).flush(null, SERVER_ERROR);
      await settle();

      expect(root.querySelector('[role="alert"]')?.textContent).toContain(
        'Could not approve the blueprint.',
      );
      expect(heading('h3')).toBe('Review the technology blueprint');
    });

    it('shows a retryable error when the blueprint cannot be read', async () => {
      await open(planningRun({ status: 'AwaitingBlueprintReview' }));
      http.expectOne(`${RUN_URL}/blueprint`).flush(null, SERVER_ERROR);
      await settle();

      expect(heading('h3')).toBe('Could not load the blueprint');

      await click('Try again');
      http.expectOne(`${RUN_URL}/blueprint`).flush(blueprint());
      await settle();

      expect(heading('h3')).toBe('Review the technology blueprint');
    });
  });

  describe('after approval', () => {
    const approved = planningRun({ status: 'BlueprintApproved' });

    async function openApproved(): Promise<void> {
      await open(approved);
      http
        .expectOne(`${RUN_URL}/blueprint`)
        .flush(
          blueprint(undefined, { status: 'BlueprintApproved', approvedAt: '2026-01-02T10:00:00' }),
        );
      await settle();
    }

    it('shows the approved blueprint read-only without taking focus', async () => {
      await openApproved();

      const title = requireElement(root, 'h3', HTMLElement);
      expect(title.textContent.trim()).toBe('Blueprint approved');
      expect(document.activeElement).not.toBe(title);
      expect(root.querySelector('rm-blueprint-choice button')).toBeNull();
    });

    it('starts a new run from the summary', async () => {
      await openApproved();

      await click('Start new run');
      http
        .expectOne({ method: 'POST', url: RUNS_URL })
        .flush({ runId: RUN_ID }, { status: 202, statusText: 'Accepted' });
      await settle();
      http.expectOne(RUN_URL).flush(planningRun());
      await settle();

      expect(heading('h3')).toBe('Planning is running');
    });

    it('takes focus when the approval was just waited for', async () => {
      await open(planningRun());

      sources.last().emitRaw(JSON.stringify(approved));
      await settle();
      http
        .expectOne(`${RUN_URL}/blueprint`)
        .flush(blueprint(undefined, { status: 'BlueprintApproved' }));
      await settle();

      expect(document.activeElement).toBe(requireElement(root, 'h3', HTMLElement));
      expect(heading('h3')).toBe('Blueprint approved');
    });
  });
});
