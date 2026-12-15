import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { type MockInstance } from 'vitest';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { DocumentAnnouncer } from '../../data-access/document-announcer.store';
import { EVENT_SOURCE_FACTORY } from '../../data-access/document-events.service';
import { DocumentIntakeStore } from '../../data-access/document-intake.store';
import { DocumentLiveProgressStore } from '../../data-access/document-live-progress.store';
import { DocumentPreviewStore } from '../../data-access/document-preview.store';
import { DocumentRowsStore } from '../../data-access/document-rows.store';
import {
  PASTE_ADDED_MESSAGE,
  documentDeletedAnnouncement,
} from '../../data-access/projects-messages';
import { PLANNING_LOAD_FAILED_MESSAGE } from '../../data-access/planning-messages';
import { PlanStore } from '../../data-access/plan.store';
import { PlanningRunStore } from '../../data-access/planning-run.store';
import { PlanningScopeStore } from '../../data-access/planning-scope.store';
import { ProjectDetailStore } from '../../data-access/project-detail.store';
import { ProjectFormStore } from '../../data-access/project-form.store';
import { FakeEventSources } from '../../testing/fake-event-source.testing';
import { clarifiedRun } from '../../testing/clarification.testing';
import { RUN_ID, planVersion, planningRun } from '../../testing/planning.testing';
import {
  PROJECT_ID,
  detail,
  document as makeDocument,
  rules,
} from '../../testing/projects.testing';
import { ProjectFocus } from '../../project-focus';
import { DocumentsTabPageComponent } from './documents-tab-page.component';

const PROJECT_URL = `/api/projects/${PROJECT_ID}`;
const RUNS_URL = `${PROJECT_URL}/planning-runs`;
const PLAN_LATEST_URL = `${PROJECT_URL}/plan-versions/latest`;
const TEAMS_URL = '/api/resource-pool/teams';
const NOT_FOUND = { status: 404, statusText: 'Not Found' };
const SERVER_ERROR = { status: 500, statusText: 'Error' };

type ScrollSpy = MockInstance<Element['scrollIntoView']>;

describe('DocumentsTabPageComponent', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        DocumentRowsStore,
        DocumentPreviewStore,
        DocumentLiveProgressStore,
        DocumentIntakeStore,
        ProjectDetailStore,
        ProjectFocus,
        PlanningRunStore,
        PlanStore,
        PlanningScopeStore,
        ProjectFormStore,
        DocumentAnnouncer,
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: EVENT_SOURCE_FACTORY, useValue: new FakeEventSources().factory },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
    document.body.replaceChildren();
  });

  async function open(
    options: {
      status?: 'Ready' | 'Queued' | 'Chunking';
      documents?: ReturnType<typeof makeDocument>[];
      run?: ReturnType<typeof planningRun> | null;
      plan?: ReturnType<typeof planVersion>;
    } = {},
  ): Promise<ComponentFixture<DocumentsTabPageComponent>> {
    const { status = 'Ready', run = null } = options;
    const { documents = [makeDocument({ fileName: 'scope.md', status })] } = options;
    const project = TestBed.inject(ProjectDetailStore).load(PROJECT_ID);
    http.expectOne(PROJECT_URL).flush(detail(documents));
    await project;
    const limits = TestBed.inject(ProjectFormStore).loadRules();
    http.expectOne('/api/projects/rules').flush(rules);
    await limits;
    const loading = TestBed.inject(PlanningRunStore).loadLatest(PROJECT_ID);
    const latest = http.expectOne(`${RUNS_URL}/latest`);
    if (run === null) {
      latest.flush(null, NOT_FOUND);
    } else {
      latest.flush(run);
    }
    await loading;
    if (options.plan !== undefined) {
      const planLoading = TestBed.inject(PlanStore).loadLatest(PROJECT_ID);
      http.expectOne(PLAN_LATEST_URL).flush(options.plan);
      await planLoading;
    }

    const fixture = TestBed.createComponent(DocumentsTabPageComponent);
    fixture.componentRef.setInput('projectId', PROJECT_ID);
    document.body.append(fixture.nativeElement as HTMLElement);
    await fixture.whenStable();
    return fixture;
  }

  /** Lets the stores' promises finish (a few microtask hops), then the view update. */
  async function settle(fixture: ComponentFixture<unknown>): Promise<void> {
    for (let hop = 0; hop < 10; hop++) {
      await Promise.resolve();
    }
    await fixture.whenStable();
  }

  function root(fixture: ComponentFixture<unknown>): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function button(fixture: ComponentFixture<unknown>, label: string): HTMLButtonElement {
    const found = Array.from(root(fixture).querySelectorAll('button')).find(
      (candidate) =>
        candidate.textContent.trim() === label || candidate.getAttribute('aria-label') === label,
    );
    if (found === undefined) {
      throw new Error(`No button "${label}".`);
    }
    return found;
  }

  function dialogButton(fixture: ComponentFixture<unknown>, label: string): HTMLButtonElement {
    const found = Array.from(
      root(fixture).querySelectorAll<HTMLButtonElement>('dialog button'),
    ).find((candidate) => candidate.textContent.trim() === label);
    if (found === undefined) {
      throw new Error(`No dialog button "${label}".`);
    }
    return found;
  }

  it('lists the documents and offers to add requirements as files or text', async () => {
    const fixture = await open();

    expect(
      requireElement(
        root(fixture),
        'rm-document-list th[scope="row"]',
        HTMLElement,
      ).textContent.trim(),
    ).toBe('scope.md');
    expect(requireElement(root(fixture), '#add-heading', HTMLElement).textContent).toBe(
      'Add requirements',
    );
    expect(root(fixture).querySelector('rm-file-drop-zone')).not.toBeNull();
    expect(root(fixture).querySelector('rm-paste-text-form')).not.toBeNull();
  });

  it('has one h2, at most one h3 and labelled Upload and Paste groups when empty', async () => {
    const fixture = await open({ documents: [] });

    expect(
      Array.from(root(fixture).querySelectorAll('rm-view h2')).map(
        (heading) => heading.textContent,
      ),
    ).toEqual(['Requirements']);
    expect(
      Array.from(root(fixture).querySelectorAll('rm-view h3')).map((heading) =>
        heading.textContent.trim(),
      ),
    ).toEqual(['No documents yet']);
    expect(root(fixture).querySelector('[role="group"]')).toBeNull();
    expect(root(fixture).querySelector('.block-label')?.textContent).toBe('Upload files');
  });

  it('shows the accepted types once, as the Upload hint the Choose files button is described by', async () => {
    const fixture = await open({ documents: [] });
    const hint = requireElement(root(fixture), '#upload-hint', HTMLElement);

    expect(hint.textContent).toContain(rules.acceptedFileExtensions.join(', '));
    expect(root(fixture).textContent.split(hint.textContent).length).toBe(2);
    expect(
      requireElement(root(fixture), 'rm-file-drop-zone button', HTMLButtonElement).getAttribute(
        'aria-describedby',
      ),
    ).toBe('upload-hint');
  });

  it('takes the accepted files and the size limit from the API rules', async () => {
    const fixture = await open();

    expect(requireElement(root(fixture), 'input[type="file"]', HTMLInputElement).accept).toBe(
      rules.acceptedFileExtensions.join(','),
    );
    expect(root(fixture).textContent).toContain(rules.acceptedFileExtensions.join(', '));
  });

  describe('the summary and the empty state', () => {
    it('counts the documents and the ready ones', async () => {
      const fixture = await open({
        documents: [
          makeDocument({ id: 'a', fileName: 'a.md', status: 'Ready' }),
          makeDocument({ id: 'b', fileName: 'b.md', status: 'Chunking' }),
          makeDocument({ id: 'c', fileName: 'c.md', status: 'Failed' }),
        ],
      });

      expect(
        Array.from(root(fixture).querySelectorAll('rm-documents-summary li')).map((item) =>
          item.textContent.trim(),
        ),
      ).toEqual(['3 documents', '1 ready', '1 processing', '1 failed']);
    });

    it('invites the first document and puts Add requirements first', async () => {
      const fixture = await open({ documents: [] });

      expect(root(fixture).textContent).toContain('Add a requirements document to start.');
      expect(root(fixture).querySelector('rm-document-list')).toBeNull();
      expect(root(fixture).querySelector('.layout')?.classList.contains('is-empty')).toBe(true);
    });

    it('has no alert while nothing went wrong', async () => {
      const fixture = await open();

      expect(root(fixture).querySelector('[role="alert"]')).toBeNull();
    });
  });

  describe('starting planning', () => {
    it('is offered to a project without a run, with the number of ready documents', async () => {
      const fixture = await open();

      expect(requireElement(root(fixture), '.start-note', HTMLElement).textContent).toBe(
        '1 document ready',
      );
      expect(button(fixture, 'Start planning').getAttribute('aria-describedby')).toBeNull();
    });

    it('says what is missing and describes the button by it', async () => {
      const fixture = await open({ status: 'Queued' });

      const note = requireElement(root(fixture), '.start-note', HTMLElement);
      expect(note.textContent).toBe('Planning needs at least one ready document.');
      expect(button(fixture, 'Start planning').getAttribute('aria-describedby')).toBe(note.id);
    });

    it('is replaced by a link to review the blueprint when it waits for review', async () => {
      const fixture = await open({ run: planningRun({ status: 'AwaitingBlueprintReview' }) });

      expect(
        Array.from(root(fixture).querySelectorAll('button')).map((b) => b.textContent.trim()),
      ).not.toContain('Start planning');
      const link = requireElement(root(fixture), 'rm-action-bar a', HTMLAnchorElement);
      expect(link.textContent.trim()).toBe('Review the blueprint');
      expect(link.getAttribute('href')).toBe(`/projects/${PROJECT_ID}/blueprint`);
    });

    it('offers to open the blueprint while the plan is being built', async () => {
      const fixture = await open({
        run: planningRun({ status: 'Running', stage: 'DecomposingTasks' }),
      });

      const link = requireElement(root(fixture), 'rm-action-bar a', HTMLAnchorElement);
      expect(link.textContent.trim()).toBe('Open the blueprint');
      expect(root(fixture).querySelector('rm-planning-run-panel')).toBeNull();
    });

    it('offers to open the plan when it is ready', async () => {
      const fixture = await open({
        run: planningRun({ status: 'PlanReady' }),
        plan: planVersion(),
      });

      const link = requireElement(root(fixture), 'rm-action-bar a', HTMLAnchorElement);
      expect(link.textContent.trim()).toBe('Open the plan');
      expect(link.getAttribute('href')).toBe(`/projects/${PROJECT_ID}/plan`);
    });

    it('has no action bar while a new run is running, even though a plan exists', async () => {
      const fixture = await open({ run: planningRun({ status: 'Running' }), plan: planVersion() });

      expect(root(fixture).querySelector('rm-action-bar')).toBeNull();
    });

    it('has no action bar and shows the run panel while the blueprint is being made', async () => {
      const fixture = await open({ run: planningRun({ status: 'Running' }) });

      expect(root(fixture).querySelector('rm-action-bar')).toBeNull();
      expect(root(fixture).querySelector('rm-planning-run-panel')).not.toBeNull();
    });

    it('has no action bar and shows the run panel when planning failed', async () => {
      const fixture = await open({ run: planningRun({ status: 'Failed' }) });

      expect(root(fixture).querySelector('rm-action-bar')).toBeNull();
      expect(root(fixture).querySelector('rm-planning-run-panel')).not.toBeNull();
    });

    it('shows the questions and Start planning again when the documents need more detail', async () => {
      const fixture = await open({
        run: clarifiedRun(),
      });

      const panel = requireElement(root(fixture), 'rm-clarification-panel', HTMLElement);
      expect(panel.textContent).toContain('Which system should be built?');
      expect(panel.textContent).toContain('Who will use it?');
      expect(button(fixture, 'Start planning again').getAttribute('aria-disabled')).not.toBe(
        'true',
      );
      expect(root(fixture).querySelector('rm-action-bar a')).toBeNull();
    });

    it('disables Start planning again without a ready document', async () => {
      const fixture = await open({
        status: 'Queued',
        run: clarifiedRun(),
      });

      const again = button(fixture, 'Start planning again');
      expect(again.getAttribute('aria-disabled')).toBe('true');
      expect(again.getAttribute('aria-describedby')).toBe('start-note');
    });

    it('shows no clarification panel for a run that is not waiting on the documents', async () => {
      const fixture = await open({ run: planningRun() });

      expect(root(fixture).querySelector('rm-clarification-panel')).toBeNull();
    });

    async function startFromDialog(fixture: ComponentFixture<unknown>): Promise<void> {
      button(fixture, 'Start planning').click();
      http.expectOne(TEAMS_URL).flush([]);
      await fixture.whenStable();
      dialogButton(fixture, 'Start planning').click();
    }

    it('asks who the plan is for before it starts a run', async () => {
      const fixture = await open();

      button(fixture, 'Start planning').click();
      http.expectOne(TEAMS_URL).flush([]);
      await fixture.whenStable();

      expect(root(fixture).querySelector('rm-planning-scope-dialog')).not.toBeNull();
      expect(root(fixture).textContent).toContain('Entire pool');
    });

    it('starts the run with the chosen scope', async () => {
      const fixture = await open();

      await startFromDialog(fixture);

      const request = http.expectOne(RUNS_URL);
      expect(request.request.body).toEqual({ mode: 'EntirePool', teamIds: [] });
      request.flush(null, { status: 500, statusText: 'Error' });
      await fixture.whenStable();
    });

    it('stays on the page and moves focus to the run panel once the API accepted the run', async () => {
      const fixture = await open();
      const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

      await startFromDialog(fixture);
      http.expectOne(RUNS_URL).flush({ runId: RUN_ID });
      await vi.waitFor(() => {
        http.expectOne(`${RUNS_URL}/${RUN_ID}`).flush(planningRun());
      });
      await vi.waitFor(() => {
        expect(document.activeElement).toBe(
          root(fixture).querySelector('rm-planning-run-panel h3'),
        );
      });

      expect(navigate).not.toHaveBeenCalled();
    });

    it('stays on the tab and shows the error when the API refuses', async () => {
      const fixture = await open();
      const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

      await startFromDialog(fixture);
      http.expectOne(RUNS_URL).flush(null, { status: 500, statusText: 'Error' });
      await fixture.whenStable();
      await fixture.whenStable();

      expect(navigate).not.toHaveBeenCalled();
      expect(requireElement(root(fixture), '[role="alert"]', HTMLElement).textContent).toContain(
        'Could not start planning.',
      );
    });
  });

  describe('when the latest run cannot be read', () => {
    it('shows an alert with Try again and no way to start planning', async () => {
      const project = TestBed.inject(ProjectDetailStore).load(PROJECT_ID);
      http.expectOne(PROJECT_URL).flush(detail([makeDocument()]));
      await project;
      const loading = TestBed.inject(PlanningRunStore).loadLatest(PROJECT_ID);
      http.expectOne(`${RUNS_URL}/latest`).flush(null, SERVER_ERROR);
      await loading;
      const fixture = TestBed.createComponent(DocumentsTabPageComponent);
      fixture.componentRef.setInput('projectId', PROJECT_ID);
      document.body.append(fixture.nativeElement as HTMLElement);
      await fixture.whenStable();

      expect(requireElement(root(fixture), '[role="alert"]', HTMLElement).textContent).toContain(
        PLANNING_LOAD_FAILED_MESSAGE,
      );
      expect(root(fixture).querySelector('rm-action-bar')).toBeNull();

      button(fixture, 'Try again').click();
      http.expectOne(`${RUNS_URL}/latest`).flush(planningRun());
      await settle(fixture);

      expect(root(fixture).querySelector('[role="alert"]')).toBeNull();
    });
  });

  describe('deleting a document', () => {
    it('asks first, then removes the row once confirmed', async () => {
      const fixture = await open();

      button(fixture, 'Delete scope.md').click();
      await fixture.whenStable();
      expect(root(fixture).textContent).toContain('Delete scope.md?');

      dialogButton(fixture, 'Delete').click();
      http.expectOne(`${PROJECT_URL}/documents/doc-1`).flush(null, {
        status: 204,
        statusText: 'No Content',
      });
      await fixture.whenStable();
      await fixture.whenStable();

      expect(root(fixture).querySelector('rm-document-list')).toBeNull();
      expect(root(fixture).textContent).toContain('Add a requirements document to start.');
    });

    it('removes the row and announces it when confirmed', async () => {
      const fixture = await open();
      button(fixture, 'Delete scope.md').click();
      await settle(fixture);

      dialogButton(fixture, 'Delete').click();
      http
        .expectOne(`${PROJECT_URL}/documents/doc-1`)
        .flush(null, { status: 204, statusText: 'No Content' });
      await settle(fixture);

      expect(root(fixture).textContent).toContain('0 documents');
      expect(TestBed.inject(DocumentAnnouncer).message()).toContain(
        documentDeletedAnnouncement('scope.md'),
      );
    });

    it('says processing stops for a document still being processed', async () => {
      const fixture = await open({ status: 'Chunking' });

      button(fixture, 'Delete scope.md').click();
      await settle(fixture);

      expect(root(fixture).textContent).toContain('Processing stops.');
    });

    it('keeps the dialog and the row when the delete fails', async () => {
      const fixture = await open();
      button(fixture, 'Delete scope.md').click();
      await settle(fixture);

      dialogButton(fixture, 'Delete').click();
      http.expectOne(`${PROJECT_URL}/documents/doc-1`).flush(null, SERVER_ERROR);
      await settle(fixture);

      expect(root(fixture).textContent).toContain('Delete scope.md?');
      expect(root(fixture).textContent).toContain('1 document');
    });

    it('returns focus to the row Delete button on Cancel', async () => {
      const fixture = await open();
      button(fixture, 'Delete scope.md').click();
      await settle(fixture);

      dialogButton(fixture, 'Cancel').click();
      await settle(fixture);

      expect(document.activeElement?.getAttribute('aria-label')).toBe('Delete scope.md');
    });

    it('keeps the row when the question is cancelled', async () => {
      const fixture = await open();

      button(fixture, 'Delete scope.md').click();
      await fixture.whenStable();
      dialogButton(fixture, 'Cancel').click();
      await fixture.whenStable();

      expect(root(fixture).querySelector('rm-document-list')?.textContent).toContain('scope.md');
    });
  });

  describe('pasting text', () => {
    function paste(fixture: ComponentFixture<unknown>, text: string): HTMLTextAreaElement {
      const box = requireElement(root(fixture), 'textarea', HTMLTextAreaElement);
      box.value = text;
      box.dispatchEvent(new Event('input'));
      return box;
    }

    it('adds a document and empties the box when the text is accepted', async () => {
      const fixture = await open({ documents: [] });
      const box = paste(fixture, '# Scope');
      await settle(fixture);

      button(fixture, 'Add text').click();
      const request = http.expectOne(`${PROJECT_URL}/documents`);
      expect(request.request.body).toBe('# Scope');
      request.flush(makeDocument({ id: 'doc-2', source: 'Pasted', status: 'Queued' }));
      await settle(fixture);

      expect(box.value).toBe('');
      expect(root(fixture).textContent).toContain('1 document');
      expect(TestBed.inject(DocumentAnnouncer).message()).toContain(PASTE_ADDED_MESSAGE);
    });

    it('keeps the text and shows the API message when it is refused', async () => {
      const fixture = await open();
      const box = paste(fixture, '   x');
      await settle(fixture);

      button(fixture, 'Add text').click();
      http
        .expectOne(`${PROJECT_URL}/documents`)
        .flush(
          { title: 'Rejected', status: 400, detail: 'The text is not valid.' },
          { status: 400, statusText: 'Bad Request' },
        );
      await settle(fixture);

      expect(box.value).toBe('   x');
      expect(root(fixture).textContent).toContain('The text is not valid.');
    });
  });

  describe('revealing a new row', () => {
    let scrollIntoView: ScrollSpy;

    beforeEach(() => {
      scrollIntoView = vi.spyOn(Element.prototype, 'scrollIntoView');
    });

    afterEach(() => {
      scrollIntoView.mockRestore();
    });

    function revealedRowButton(): unknown {
      return scrollIntoView.mock.contexts.find(
        (context) =>
          context instanceof HTMLButtonElement && context.dataset['rowKey'] !== undefined,
      );
    }

    async function pasteAndAdd(fixture: ComponentFixture<unknown>): Promise<void> {
      const box = requireElement(root(fixture), 'textarea', HTMLTextAreaElement);
      box.value = '# Scope';
      box.dispatchEvent(new Event('input'));
      await settle(fixture);
      button(fixture, 'Add text').click();
      http
        .expectOne(`${PROJECT_URL}/documents`)
        .flush(makeDocument({ id: 'doc-2', source: 'Pasted', status: 'Queued' }));
      await settle(fixture);
    }

    it('scrolls the row of an added file into view', async () => {
      const fixture = await open();
      const drop = new Event('drop', { cancelable: true });
      Object.defineProperty(drop, 'dataTransfer', {
        value: { files: [new File(['# Scope'], 'scope.md')] },
      });

      requireElement(root(fixture), 'rm-file-drop-zone .zone', HTMLElement).dispatchEvent(drop);
      http
        .expectOne(`${PROJECT_URL}/documents?fileName=scope.md`)
        .flush(makeDocument({ id: 'doc-2' }));
      await settle(fixture);

      expect(revealedRowButton()).toBeInstanceOf(HTMLButtonElement);
    });

    it('scrolls the row of pasted text into view', async () => {
      const fixture = await open();

      await pasteAndAdd(fixture);

      expect(revealedRowButton()).toBeInstanceOf(HTMLButtonElement);
    });
  });

  describe('refreshing a document status', () => {
    it('moves focus to the row Delete button once the row follows live progress again', async () => {
      const fixture = await open();
      TestBed.inject(DocumentRowsStore).update('doc-1', (row) => ({
        ...row,
        liveProgress: 'lost',
      }));
      await settle(fixture);
      const refresh = button(fixture, 'Refresh status scope.md');
      refresh.focus();

      refresh.click();
      http
        .expectOne(`${PROJECT_URL}/documents/doc-1`)
        .flush(makeDocument({ fileName: 'scope.md', status: 'Ready' }));
      await settle(fixture);

      expect(document.activeElement?.getAttribute('aria-label')).toBe('Delete scope.md');
    });
  });

  describe('previewing a document', () => {
    it('asks the preview store for the row document when Preview is pressed', async () => {
      const fixture = await open();
      const opened = vi.spyOn(TestBed.inject(DocumentPreviewStore), 'open').mockResolvedValue();

      root(fixture).querySelector<HTMLButtonElement>('[data-action="preview"]')?.click();

      expect(opened).toHaveBeenCalledWith({
        projectId: PROJECT_ID,
        documentId: 'doc-1',
        fileName: 'scope.md',
      });
    });
  });

  describe('leaving the tab', () => {
    it('lets go of the drop zone, the paste form and the list the focus helper held', async () => {
      const fixture = await open();
      const detach = vi.spyOn(TestBed.inject(ProjectFocus), 'detachDocuments');

      fixture.destroy();

      expect(detach).toHaveBeenCalledOnce();
    });
  });

  it('moves focus to the documents heading', async () => {
    const fixture = await open();

    fixture.componentInstance.focusHeading();

    expect(document.activeElement).toBe(requireElement(root(fixture), 'h2', HTMLElement));
  });
});
