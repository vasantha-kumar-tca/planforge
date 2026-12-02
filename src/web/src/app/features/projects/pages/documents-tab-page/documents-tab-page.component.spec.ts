import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { type MockInstance } from 'vitest';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { setScrollSize } from '../../../../shared/ui/testing/resize-observer.testing';
import { DocumentAnnouncer } from '../../data-access/document-announcer.store';
import { EVENT_SOURCE_FACTORY } from '../../data-access/document-events.service';
import { DocumentIntakeStore } from '../../data-access/document-intake.store';
import { DocumentLiveProgressStore } from '../../data-access/document-live-progress.store';
import { DocumentRowsStore } from '../../data-access/document-rows.store';
import {
  PASTE_ADDED_MESSAGE,
  documentDeletedAnnouncement,
} from '../../data-access/projects-messages';
import { PlanningRunStore } from '../../data-access/planning-run.store';
import { ProjectDetailStore } from '../../data-access/project-detail.store';
import { ProjectFormStore } from '../../data-access/project-form.store';
import { FakeEventSources } from '../../testing/fake-event-source.testing';
import { RUN_ID, planningRun } from '../../testing/planning.testing';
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
const NOT_FOUND = { status: 404, statusText: 'Not Found' };
const SERVER_ERROR = { status: 500, statusText: 'Error' };

type ScrollSpy = MockInstance<Element['scrollIntoView']>;

describe('DocumentsTabPageComponent', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        DocumentRowsStore,
        DocumentLiveProgressStore,
        DocumentIntakeStore,
        ProjectDetailStore,
        ProjectFocus,
        PlanningRunStore,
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

    expect(requireElement(root(fixture), 'rm-document-list', HTMLElement).textContent).toContain(
      'scope.md',
    );
    expect(requireElement(root(fixture), '#add-heading', HTMLElement).textContent).toBe(
      'Add requirements',
    );
    expect(root(fixture).querySelector('rm-file-drop-zone')).not.toBeNull();
    expect(root(fixture).querySelector('rm-paste-text-form')).not.toBeNull();
  });

  it('takes the accepted files and the size limit from the API rules', async () => {
    const fixture = await open();

    expect(requireElement(root(fixture), 'input[type="file"]', HTMLInputElement).accept).toBe(
      rules.acceptedFileExtensions.join(','),
    );
    expect(root(fixture).textContent).toContain(rules.acceptedFileExtensions.join(', '));
  });

  describe('starting planning', () => {
    it('is offered to a project without a run, and says what is missing', async () => {
      const fixture = await open({ status: 'Queued' });

      expect(root(fixture).querySelector('rm-planning-start-panel')).not.toBeNull();
      expect(root(fixture).textContent).toContain(
        'Planning needs at least one ready document. Add requirements below.',
      );
    });

    it('is not offered once the project has a run', async () => {
      const fixture = await open({ run: planningRun() });

      expect(root(fixture).querySelector('rm-planning-start-panel')).toBeNull();
    });

    it('opens the Blueprint tab once the API accepted the run', async () => {
      const fixture = await open();
      const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

      button(fixture, 'Start planning').click();
      http.expectOne(RUNS_URL).flush({ runId: RUN_ID });
      await vi.waitFor(() => {
        http.expectOne(`${RUNS_URL}/${RUN_ID}`).flush(planningRun());
      });
      await vi.waitFor(() => {
        expect(navigate).toHaveBeenCalled();
      });

      expect(navigate).toHaveBeenCalledWith(['/projects', PROJECT_ID, 'blueprint']);
    });

    it('stays on the tab and shows the error when the API refuses', async () => {
      const fixture = await open();
      const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

      button(fixture, 'Start planning').click();
      http.expectOne(RUNS_URL).flush(null, { status: 500, statusText: 'Error' });
      await fixture.whenStable();
      await fixture.whenStable();

      expect(navigate).not.toHaveBeenCalled();
      expect(root(fixture).querySelector('rm-planning-start-panel .error')).not.toBeNull();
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

      expect(root(fixture).querySelector('rm-document-list')?.textContent).not.toContain(
        'scope.md',
      );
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

      expect(root(fixture).textContent).toContain('Documents (0)');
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
      expect(root(fixture).textContent).toContain('Documents (1)');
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
      expect(root(fixture).textContent).toContain('Documents (1)');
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

    async function openWithOverflowingDocuments(): Promise<ComponentFixture<unknown>> {
      const fixture = await open();
      setScrollSize(requireElement(root(fixture), 'rm-document-list .body', HTMLElement), 600, 200);
      return fixture;
    }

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

    it('scrolls the row of an added file into the Documents panel', async () => {
      const fixture = await openWithOverflowingDocuments();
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

    it('scrolls the row of pasted text into the Documents panel', async () => {
      const fixture = await openWithOverflowingDocuments();

      await pasteAndAdd(fixture);

      expect(revealedRowButton()).toBeInstanceOf(HTMLButtonElement);
    });

    it('does not scroll when the Documents panel does not overflow', async () => {
      const fixture = await open();

      await pasteAndAdd(fixture);

      expect(scrollIntoView).not.toHaveBeenCalled();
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

    expect(document.activeElement).toBe(
      requireElement(root(fixture), '#documents-heading', HTMLElement),
    );
  });
});
