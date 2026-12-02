import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { DocumentAnnouncer } from '../../data-access/document-announcer.store';
import { EVENT_SOURCE_FACTORY } from '../../data-access/document-events.service';
import { type PlanningRun } from '../../models/planning.model';
import { FakeEventSources } from '../../testing/fake-event-source.testing';
import { setViewport } from '../../../../shared/ui/testing/viewport.testing';
import {
  blueprint,
  planningRun,
  planVersion,
  RUN_ID,
  VERSION_ID,
} from '../../testing/planning.testing';
import { PROJECT_ID } from '../../testing/projects.testing';
import { PlanningSectionComponent } from './planning-section.component';

const VERSIONS_URL = `/api/projects/${PROJECT_ID}/plan-versions`;
const LATEST_PLAN_URL = `${VERSIONS_URL}/latest`;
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
        provideRouter([]),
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

    it('focuses the heading of the shown view when the run reads back as already approved', async () => {
      await openAwaitingReview();

      await click('Approve blueprint');
      http
        .expectOne({ method: 'POST', url: `${RUN_URL}/blueprint-decision` })
        .flush({ runId: RUN_ID }, { status: 202, statusText: 'Accepted' });
      await settle();
      http.expectOne(RUN_URL).flush(planningRun({ status: 'BlueprintApproved' }));
      await settle();
      http
        .expectOne(`${RUN_URL}/blueprint`)
        .flush(blueprint(undefined, { status: 'BlueprintApproved' }));
      await settle();

      const title = requireElement(root, 'h3', HTMLElement);
      expect(title.textContent.trim()).toBe('Blueprint approved');
      expect(document.activeElement).toBe(title);
    });

    async function approveReadingBackAsApproved(): Promise<void> {
      await openAwaitingReview();
      await click('Approve blueprint');
      http
        .expectOne({ method: 'POST', url: `${RUN_URL}/blueprint-decision` })
        .flush({ runId: RUN_ID }, { status: 202, statusText: 'Accepted' });
      await settle();
      http.expectOne(RUN_URL).flush(planningRun({ status: 'BlueprintApproved' }));
      await settle();
    }

    it('focuses the error heading when the blueprint cannot be read after approving', async () => {
      await approveReadingBackAsApproved();
      http.expectOne(`${RUN_URL}/blueprint`).flush(null, SERVER_ERROR);
      await settle();

      const title = requireElement(root, 'h3', HTMLElement);
      expect(title.textContent.trim()).toBe('Could not load the blueprint');
      expect(document.activeElement).toBe(title);
    });

    it('does not move focus to a heading rendered after the section was reset to another project', async () => {
      const otherProjectId = 'other-project';
      await approveReadingBackAsApproved();

      fixture.componentRef.setInput('projectId', otherProjectId);
      fixture.detectChanges();
      http.expectOne(`/api/projects/${otherProjectId}/planning-runs/latest`).flush(null, NOT_FOUND);
      await settle();
      expect(heading('h3')).toBe('No planning run yet');

      fixture.componentRef.setInput('projectId', PROJECT_ID);
      fixture.detectChanges();
      http
        .expectOne(`${RUNS_URL}/latest`)
        .flush(planningRun({ status: 'AwaitingBlueprintReview' }));
      await settle();
      // The read the approval started is still open (its project was left); the newest one is current.
      http.match(`${RUN_URL}/blueprint`).at(-1)?.flush(blueprint());
      await settle();

      const title = requireElement(root, 'h3', HTMLElement);
      expect(title.textContent.trim()).toBe('Review the technology blueprint');
      expect(document.activeElement).not.toBe(title);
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

    it('shows the approved blueprint once the approval was waited for', async () => {
      await open(planningRun());

      sources.last().emitRaw(JSON.stringify(approved));
      await settle();
      http
        .expectOne(`${RUN_URL}/blueprint`)
        .flush(blueprint(undefined, { status: 'BlueprintApproved' }));
      await settle();
      expect(heading('h3')).toBe('Blueprint approved');
    });

    it('links a refused start to the Start new run button of the older approved run', async () => {
      await openApproved();

      await click('Start new run');
      http
        .expectOne({ method: 'POST', url: RUNS_URL })
        .flush(
          { title: 'No documents', status: 422, detail: 'Add a ready document first.' },
          { status: 422, statusText: 'Unprocessable Entity' },
        );
      await settle();

      expect(requireElement(root, '#blueprint-start-error', HTMLElement).textContent).toContain(
        'Add a ready document first.',
      );
      expect(button('Start new run').getAttribute('aria-describedby')).toContain(
        'blueprint-start-error',
      );
    });

    it('says an older approved run has no tasks and offers a new run', async () => {
      await openApproved();

      expect(root.textContent).toContain('Start a new run to get tasks.');
    });
  });

  describe('when the plan is ready', () => {
    const ready = planningRun({ status: 'PlanReady', stage: 'AllocatingCapacity' });

    async function openReady(): Promise<void> {
      setViewport('wide');
      await open(ready);
      http.expectOne(LATEST_PLAN_URL).flush(planVersion());
      await settle();
    }

    afterEach(() => {
      setViewport('narrow');
    });

    it('shows the plan summary, the task table and the people', async () => {
      await openReady();

      expect(heading('h3')).toBe('Plan version 1');
      expect(root.querySelectorAll('tbody tr')).toHaveLength(3);
      expect(root.textContent).toContain('People and utilisation');
    });

    it('shows a loading state until the plan arrives', async () => {
      await open(ready);

      expect(root.textContent).toContain('Loading the plan…');
      http.expectOne(LATEST_PLAN_URL).flush(planVersion());
      await settle();
      expect(root.textContent).not.toContain('Loading the plan…');
    });

    it('shows a retryable error when the plan cannot be read', async () => {
      await open(ready);
      http.expectOne(LATEST_PLAN_URL).flush(null, SERVER_ERROR);
      await settle();

      expect(heading('h3')).toBe('Could not load the plan');

      await click('Try again');
      http.expectOne(LATEST_PLAN_URL).flush(planVersion());
      await settle();

      expect(heading('h3')).toBe('Plan version 1');
    });

    it('says the plan could not be found on 404 Plans.NoPlanYet', async () => {
      await open(ready);
      http
        .expectOne(LATEST_PLAN_URL)
        .flush({ title: 'No plan', status: 404, code: 'Plans.NoPlanYet' }, NOT_FOUND);
      await settle();

      expect(heading('h3')).toBe('The plan could not be found.');
      expect(button('Refresh status')).toBeTruthy();
    });

    it('saves an estimate as a new version and returns focus to the Edit button', async () => {
      await openReady();

      await click('Edit');
      const input = requireElement(root, '#hours-field', HTMLInputElement);
      input.value = '24';
      input.dispatchEvent(new Event('input'));
      await click('Save');
      const request = http.expectOne(`${VERSIONS_URL}/${VERSION_ID}/estimate-changes`);
      expect(request.request.body).toEqual({ taskId: 'T1', estimatedHours: 24 });
      request.flush(planVersion({ number: 2, basedOnVersionNumber: 1 }), {
        status: 201,
        statusText: 'Created',
      });
      await settle();

      expect(heading('h3')).toBe('Plan version 2');
      expect(root.querySelector('#hours-field')).toBeNull();
      expect(document.activeElement).toBe(requireElement(root, '[data-edit="T1"]', HTMLElement));
    });

    it('shows the API message under the field on a 400', async () => {
      await openReady();

      await click('Edit');
      await click('Save');
      http.expectOne(`${VERSIONS_URL}/${VERSION_ID}/estimate-changes`).flush(
        {
          title: 'Validation failed',
          status: 400,
          errors: { estimatedHours: ['Hours must be above 0 and at most 80.'] },
        },
        { status: 400, statusText: 'Bad Request' },
      );
      await settle();

      expect(requireElement(root, '#hours-error', HTMLElement).textContent).toContain(
        'Hours must be above 0 and at most 80.',
      );
      expect(
        requireElement(root, '#hours-field', HTMLInputElement).getAttribute('aria-invalid'),
      ).toBe('true');
    });

    it('shows the latest version with an alert when the plan changed meanwhile (409)', async () => {
      await openReady();

      await click('Edit');
      await click('Save');
      http
        .expectOne(`${VERSIONS_URL}/${VERSION_ID}/estimate-changes`)
        .flush({ title: 'Stale', status: 409 }, { status: 409, statusText: 'Conflict' });
      await settle();
      http.expectOne(LATEST_PLAN_URL).flush(planVersion({ number: 3 }));
      await settle();

      expect(heading('h3')).toBe('Plan version 3');
      expect(requireElement(root, '[role="alert"]', HTMLElement).textContent).toContain(
        'The plan changed while you were editing. Your change was not saved.',
      );
      expect(document.activeElement).toBe(requireElement(root, 'h3', HTMLElement));
    });

    const CHANGE_URL = `${VERSIONS_URL}/${VERSION_ID}/estimate-changes`;

    async function refuseEstimate(
      status: number,
      body: object | null,
      statusText: string,
    ): Promise<void> {
      await click('Edit');
      await click('Save');
      http.expectOne(CHANGE_URL).flush(body, { status, statusText });
      await settle();
    }

    function planAlert(): string {
      return requireElement(root, '.alerts', HTMLElement).textContent;
    }

    it('clears an old Start new run error when an estimate save starts', async () => {
      await openReady();
      await click('Start new run');
      http
        .expectOne({ method: 'POST', url: RUNS_URL })
        .flush(
          { title: 'No documents', status: 422, detail: 'Add a ready document first.' },
          { status: 422, statusText: 'Unprocessable Entity' },
        );
      await settle();
      expect(planAlert()).toContain('Add a ready document first.');

      await click('Edit');
      await click('Save');

      expect(planAlert()).not.toContain('Add a ready document first.');
      expect(root.querySelector('#plan-start-error')).toBeNull();
      http.expectOne(CHANGE_URL).flush(planVersion({ number: 2 }), {
        status: 201,
        statusText: 'Created',
      });
      await settle();
    });

    it('returns focus to the hours field on a 400, so its message is read', async () => {
      await openReady();

      await refuseEstimate(
        400,
        {
          title: 'Validation failed',
          status: 400,
          errors: { estimatedHours: ['Hours must be above 0 and at most 80.'] },
        },
        'Bad Request',
      );

      const field = requireElement(root, '#hours-field', HTMLInputElement);
      expect(document.activeElement).toBe(field);
      expect(field.getAttribute('aria-describedby')).toBe('hours-hint hours-error');
      expect(root.querySelector('#hours-error')?.textContent).toContain('above 0');
    });

    it('shows the message of a 400 without a code for a blank task id', async () => {
      await openReady();

      await refuseEstimate(
        400,
        {
          title: 'Validation failed',
          status: 400,
          errors: { taskId: ['The task ID is required.'] },
        },
        'Bad Request',
      );

      expect(root.querySelector('#hours-error')?.textContent).toContain('The task ID is required.');
    });

    it('returns focus to the hours field when the value is not a number', async () => {
      await openReady();

      await click('Edit');
      const input = requireElement(root, '#hours-field', HTMLInputElement);
      input.value = 'abc';
      input.dispatchEvent(new Event('input'));
      await click('Save');

      http.expectNone(CHANGE_URL);
      expect(document.activeElement).toBe(input);
      expect(root.querySelector('#hours-error')?.textContent).toContain('Enter a number of hours.');
    });

    it('treats a 404 Plans.VersionNotFound like a 409: alert, reload, heading focus', async () => {
      await openReady();

      await refuseEstimate(
        404,
        { title: 'Not found', status: 404, code: 'Plans.VersionNotFound' },
        'Not Found',
      );
      http.expectOne(LATEST_PLAN_URL).flush(planVersion({ number: 3 }));
      await settle();

      expect(heading('h3')).toBe('Plan version 3');
      expect(planAlert()).toContain('The plan changed while you were editing.');
      expect(root.querySelector('.alerts a')).toBeNull();
      expect(document.activeElement).toBe(requireElement(root, 'h3', HTMLElement));
    });

    it('says the project is gone on any other 404, with a link, no reload and focus on it', async () => {
      await openReady();

      await refuseEstimate(404, { title: 'Not found', status: 404 }, 'Not Found');

      http.expectNone(LATEST_PLAN_URL);
      expect(planAlert()).toContain('This project no longer exists. Your change was not saved.');
      const link = requireElement(root, '.alerts a', HTMLAnchorElement);
      expect(link.textContent.trim()).toBe('Back to projects');
      expect(document.activeElement).toBe(link);
      expect(root.querySelector('#hours-field')).toBeNull();
    });

    it('shows the plan as updating, not dimmed, while it reloads after a 409', async () => {
      await openReady();

      await refuseEstimate(409, { title: 'Stale', status: 409 }, 'Conflict');

      const plan = requireElement(root, '.plan', HTMLElement);
      expect(plan.getAttribute('aria-busy')).toBe('true');
      expect(root.textContent).toContain('Updating the plan…');
      expect(
        requireElement(root, '[data-edit="T1"]', HTMLElement).getAttribute('aria-disabled'),
      ).toBe('true');
      expect(button('Start new run').getAttribute('aria-disabled')).toBe('true');

      http.expectOne(LATEST_PLAN_URL).flush(planVersion({ number: 3 }));
      await settle();

      expect(plan.getAttribute('aria-busy')).toBe('false');
      expect(root.textContent).not.toContain('Updating the plan…');
    });

    it('moves focus to the error state when the reload after a 409 fails', async () => {
      await openReady();

      await refuseEstimate(409, { title: 'Stale', status: 409 }, 'Conflict');
      http.expectOne(LATEST_PLAN_URL).flush(null, SERVER_ERROR);
      await settle();

      expect(heading('h3')).toBe('Could not load the plan');
      expect(document.activeElement).toBe(requireElement(root, 'h3', HTMLElement));
    });

    it('moves focus to the not-found state when the reload after a 409 finds no plan', async () => {
      await openReady();

      await refuseEstimate(409, { title: 'Stale', status: 409 }, 'Conflict');
      http
        .expectOne(LATEST_PLAN_URL)
        .flush({ title: 'No plan', status: 404, code: 'Plans.NoPlanYet' }, NOT_FOUND);
      await settle();

      expect(heading('h3')).toBe('The plan could not be found.');
      expect(document.activeElement).toBe(requireElement(root, 'h3', HTMLElement));
    });

    describe('Start new run', () => {
      it('is the first control of the plan, with its hint', async () => {
        await openReady();

        expect(root.querySelector('button')?.textContent.trim()).toBe('Start new run');
        expect(root.textContent).toContain('A new run analyses your documents again.');
      });

      it('starts a run and moves focus to the run panel heading', async () => {
        await openReady();

        await click('Start new run');
        http
          .expectOne({ method: 'POST', url: RUNS_URL })
          .flush({ runId: RUN_ID }, { status: 202, statusText: 'Accepted' });
        await settle();
        http.expectOne(RUN_URL).flush(planningRun());
        await settle();

        expect(heading('h3')).toBe('Planning is running');
        expect(document.activeElement).toBe(requireElement(root, 'h3', HTMLElement));
      });

      it('shows the API message of a 422, keeps focus on the button and describes it', async () => {
        await openReady();

        button('Start new run').focus();
        await click('Start new run');
        http
          .expectOne({ method: 'POST', url: RUNS_URL })
          .flush(
            { title: 'No documents', status: 422, detail: 'Add a ready document first.' },
            { status: 422, statusText: 'Unprocessable Entity' },
          );
        await settle();

        expect(planAlert()).toContain('Add a ready document first.');
        expect(heading('h3')).toBe('Plan version 1');
        expect(document.activeElement).toBe(button('Start new run'));
        expect(button('Start new run').getAttribute('aria-describedby')).toBe(
          'plan-start-hint plan-start-error',
        );
        expect(requireElement(root, '#plan-start-error', HTMLElement).textContent).toContain(
          'Add a ready document first.',
        );
      });

      it('says the project is gone on a 404, with a link back', async () => {
        await openReady();

        await click('Start new run');
        http.expectOne({ method: 'POST', url: RUNS_URL }).flush(null, NOT_FOUND);
        await settle();

        expect(planAlert()).toContain('This project no longer exists.');
        expect(requireElement(root, '.alerts a', HTMLAnchorElement).textContent.trim()).toBe(
          'Back to projects',
        );
      });

      it('says it could not start on a server failure and keeps the plan', async () => {
        await openReady();

        await click('Start new run');
        http.expectOne({ method: 'POST', url: RUNS_URL }).flush(null, SERVER_ERROR);
        await settle();

        expect(planAlert()).toContain('Could not start planning. Try again.');
        expect(heading('h3')).toBe('Plan version 1');
      });

      it('shows the active run and focuses its heading on a 409', async () => {
        await openReady();

        await click('Start new run');
        http
          .expectOne({ method: 'POST', url: RUNS_URL })
          .flush(
            { title: 'Active', status: 409, detail: 'A run is already active.' },
            { status: 409, statusText: 'Conflict' },
          );
        await settle();
        http.expectOne(`${RUNS_URL}/latest`).flush(planningRun());
        await settle();

        expect(heading('h3')).toBe('Planning is running');
        expect(document.activeElement).toBe(requireElement(root, 'h3', HTMLElement));
      });

      it('keeps Start new run busy until the reload after a 409 has finished', async () => {
        await openReady();

        await click('Start new run');
        http
          .expectOne({ method: 'POST', url: RUNS_URL })
          .flush({ title: 'Active', status: 409 }, { status: 409, statusText: 'Conflict' });
        await settle();

        expect(button('Starting…').getAttribute('aria-disabled')).toBe('true');

        http.expectOne(`${RUNS_URL}/latest`).flush(planningRun());
        await settle();

        expect(root.textContent).not.toContain('Start new run');
      });
    });

    describe('focus on arrival at Plan ready', () => {
      afterEach(() => {
        document.querySelector('#elsewhere')?.remove();
      });

      it('stays where it is when the user is elsewhere on the page', async () => {
        setViewport('wide');
        await open(planningRun());
        const elsewhere = document.createElement('input');
        elsewhere.id = 'elsewhere';
        document.body.append(elsewhere);
        elsewhere.focus();

        sources.last().emitRaw(JSON.stringify(ready));
        await settle();
        http.expectOne(LATEST_PLAN_URL).flush(planVersion());
        await settle();

        expect(heading('h3')).toBe('Plan version 1');
        expect(document.activeElement).toBe(elsewhere);
      });

      it('moves to the heading when focus is inside the planning section', async () => {
        setViewport('wide');
        await open(planningRun());
        root.querySelector('button')?.focus();

        sources.last().emitRaw(JSON.stringify(ready));
        await settle();
        http.expectOne(LATEST_PLAN_URL).flush(planVersion());
        await settle();

        expect(document.activeElement).toBe(requireElement(root, 'h3', HTMLElement));
      });
    });

    it('takes focus when the plan was just waited for', async () => {
      setViewport('wide');
      await open(planningRun());

      sources.last().emitRaw(JSON.stringify(ready));
      await settle();
      http.expectOne(LATEST_PLAN_URL).flush(planVersion());
      await settle();

      expect(document.activeElement).toBe(requireElement(root, 'h3', HTMLElement));
    });
  });
});
