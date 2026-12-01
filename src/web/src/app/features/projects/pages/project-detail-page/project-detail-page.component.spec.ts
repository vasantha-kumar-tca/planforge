import { type MockInstance } from 'vitest';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { Title } from '@angular/platform-browser';
import { provideRouter } from '@angular/router';
import { setViewport } from '../../../../shared/ui/testing/viewport.testing';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { setScrollSize } from '../../../../shared/ui/testing/resize-observer.testing';
import { DocumentAnnouncer } from '../../data-access/document-announcer.store';
import { EVENT_SOURCE_FACTORY } from '../../data-access/document-events.service';
import { uploadingRow } from '../../data-access/document-row';
import { DocumentRowsStore } from '../../data-access/document-rows.store';
import { ProjectFormStore } from '../../data-access/project-form.store';
import {
  documentDeletedAnnouncement,
  PASTE_ADDED_MESSAGE,
} from '../../data-access/projects-messages';
import { FakeEventSources } from '../../testing/fake-event-source.testing';
import {
  detail,
  document as makeDocument,
  PROJECT_ID,
  rules,
} from '../../testing/projects.testing';
import { ProjectDetailPageComponent } from './project-detail-page.component';

type ScrollSpy = MockInstance<Element['scrollIntoView']>;

const PROJECT_URL = `/api/projects/${PROJECT_ID}`;
const RULES_URL = '/api/projects/rules';
const LATEST_RUN_URL = `${PROJECT_URL}/planning-runs/latest`;
const SERVER_ERROR = { status: 500, statusText: 'Error' };

describe('ProjectDetailPageComponent', () => {
  let fixture: ComponentFixture<ProjectDetailPageComponent>;
  let http: HttpTestingController;
  let root: HTMLElement;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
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
    answerPlanning();
    http.verify();
    document.body.replaceChildren();
    setViewport('narrow');
  });

  /** The planning section asks for the latest run once the project shows; these specs have none. */
  function answerPlanning(): void {
    for (const request of http.match(LATEST_RUN_URL)) {
      request.flush(null, { status: 404, statusText: 'Not Found' });
    }
  }

  /** Lets the stores' promises finish (a few microtask hops), then the view update. */
  async function settle(): Promise<void> {
    await settleOnce();
    answerPlanning();
    await settleOnce();
  }

  async function settleOnce(): Promise<void> {
    for (let hop = 0; hop < 10; hop++) {
      await Promise.resolve();
    }
    await fixture.whenStable();
  }

  function create(): void {
    fixture = TestBed.createComponent(ProjectDetailPageComponent);
    fixture.componentRef.setInput('projectId', PROJECT_ID);
    root = fixture.nativeElement as HTMLElement;
    document.body.append(root);
    fixture.detectChanges();
  }

  /** A deep link: the page asks for the project and the limits itself. */
  async function open(documents: ReturnType<typeof makeDocument>[] = []): Promise<void> {
    create();
    http.expectOne(PROJECT_URL).flush(detail(documents));
    http.expectOne(RULES_URL).flush(rules);
    await settle();
  }

  function rowsStore(): DocumentRowsStore {
    return fixture.debugElement.injector.get(DocumentRowsStore);
  }

  function button(label: string): HTMLButtonElement {
    const match = Array.from(root.querySelectorAll('button')).find(
      (candidate) =>
        candidate.textContent.trim() === label || candidate.getAttribute('aria-label') === label,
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

  function dialogButton(label: string): HTMLButtonElement {
    const match = Array.from(root.querySelectorAll<HTMLButtonElement>('footer button')).find(
      (candidate) => candidate.textContent.trim() === label,
    );
    if (match === undefined) {
      throw new Error(`No dialog button "${label}".`);
    }
    return match;
  }

  it('shows a loading state while the project loads', () => {
    create();

    expect(root.textContent).toContain('Loading the project…');
    http.expectOne(PROJECT_URL).flush(detail());
    http.expectOne(RULES_URL).flush(rules);
  });

  it('shows planning between the header and the documents, ready once a document is ready', async () => {
    await open([makeDocument({ fileName: 'scope.md', status: 'Ready' })]);

    const planning = requireElement(root, 'rm-planning-section', HTMLElement);
    const documents = requireElement(root, 'rm-document-list', HTMLElement);
    expect(planning.compareDocumentPosition(documents) & Node.DOCUMENT_POSITION_FOLLOWING).not.toBe(
      0,
    );
    expect(requireElement(planning, 'h2', HTMLElement).textContent).toBe('Planning');
    expect(planning.textContent).not.toContain('Planning needs at least one ready document.');
  });

  it('tells planning there is no ready document yet', async () => {
    await open([makeDocument({ fileName: 'scope.md', status: 'Queued' })]);

    expect(requireElement(root, 'rm-planning-section', HTMLElement).textContent).toContain(
      'Planning needs at least one ready document.',
    );
  });

  it('shows the project, how to add requirements and its documents', async () => {
    await open([makeDocument({ fileName: 'scope.md' })]);

    expect(requireElement(root, 'h1', HTMLHeadingElement).textContent).toBe('Payments revamp');
    expect(root.textContent).toContain('Add requirements');
    expect(root.textContent).toContain('Documents (1)');
    expect(root.textContent).toContain('scope.md');
  });

  it('puts the documents before the Add requirements panel', async () => {
    await open([makeDocument({ fileName: 'scope.md' })]);

    const documents = requireElement(root, '#documents-heading', HTMLElement);
    const addRequirements = requireElement(root, '#add-heading', HTMLElement);

    expect(
      documents.compareDocumentPosition(addRequirements) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
  });

  describe.each(['wide', 'narrow'] as const)('at a %s viewport', (viewport) => {
    beforeEach(() => {
      setViewport(viewport);
    });

    it('reaches the document actions before the Add requirements controls by keyboard', async () => {
      await open([makeDocument({ id: 'a', fileName: 'scope.md' })]);

      const focusable = Array.from(
        root.querySelectorAll<HTMLElement>('button, a[href], input, textarea'),
      );
      const deleteAction = requireElement(root, 'button[data-action="delete"]', HTMLButtonElement);
      const pasteField = requireElement(root, 'textarea', HTMLTextAreaElement);

      expect(focusable.indexOf(deleteAction)).toBeLessThan(focusable.indexOf(pasteField));
    });

    it('renders documents as a table only on a wide viewport', async () => {
      await open([makeDocument({ fileName: 'scope.md' })]);

      expect(root.querySelector('table') !== null).toBe(viewport === 'wide');
    });
  });

  it('titles the browser tab with the project name', async () => {
    await open();

    expect(TestBed.inject(Title).getTitle()).toBe('Payments revamp · ReqMapper');
  });

  it('takes the accepted files and the size limit from the API rules', async () => {
    await open();

    expect(root.textContent).toContain('Accepted: .txt, .md, .markdown. Up to 100 MB per file.');
    expect(requireElement(root, 'input[type="file"]', HTMLInputElement).accept).toBe(
      '.txt,.md,.markdown',
    );
  });

  it('loads the limits on a deep link and does not ask again when the list already did', async () => {
    const loadingRules = TestBed.inject(ProjectFormStore).loadRules();
    http.expectOne(RULES_URL).flush(rules);
    await loadingRules;
    create();

    http.expectOne(PROJECT_URL).flush(detail());
    await settle();

    expect(root.textContent).toContain('Accepted: .txt, .md, .markdown.');
  });

  it('shows the load error when the limits cannot be loaded', async () => {
    create();
    http.expectOne(PROJECT_URL).flush(detail());
    http.expectOne(RULES_URL).flush(null, SERVER_ERROR);
    await settle();

    expect(root.textContent).toContain('Could not load this project');
    expect(root.querySelector('rm-file-drop-zone')).toBeNull();
  });

  it('waits for the limits before showing the page', async () => {
    create();
    http.expectOne(PROJECT_URL).flush(detail());
    await settle();

    expect(root.textContent).toContain('Loading the project…');
    expect(root.querySelector('rm-file-drop-zone')).toBeNull();
    http.expectOne(RULES_URL).flush(rules);
  });

  it('says the project no longer exists on a 404', async () => {
    create();
    http.expectOne(PROJECT_URL).flush(null, { status: 404, statusText: 'Not Found' });
    http.expectOne(RULES_URL).flush(rules);
    await settle();

    expect(requireElement(root, 'h1', HTMLHeadingElement).textContent).toContain(
      'This project no longer exists',
    );
    expect(root.querySelector('rm-file-drop-zone')).toBeNull();
  });

  it('explains a failed load and loads again on Try again', async () => {
    create();
    http.expectOne(PROJECT_URL).flush(null, SERVER_ERROR);
    http.expectOne(RULES_URL).flush(rules);
    await settle();
    expect(root.textContent).toContain('Could not load this project');

    await click('Try again');
    http.expectOne(PROJECT_URL).flush(detail());
    await settle();

    expect(root.textContent).toContain('Add requirements');
  });

  describe('pasting text', () => {
    function paste(text: string): HTMLTextAreaElement {
      const box = requireElement(root, 'textarea', HTMLTextAreaElement);
      box.value = text;
      box.dispatchEvent(new Event('input'));
      return box;
    }

    it('adds a document and empties the box when the text is accepted', async () => {
      await open();
      const box = paste('# Scope');
      await settle();

      await click('Add text');
      const request = http.expectOne(`${PROJECT_URL}/documents`);
      expect(request.request.body).toBe('# Scope');
      request.flush(makeDocument({ id: 'doc-2', source: 'Pasted', status: 'Queued' }));
      await settle();

      expect(box.value).toBe('');
      expect(root.textContent).toContain('Documents (1)');
      expect(root.textContent).toContain(PASTE_ADDED_MESSAGE);
    });

    it('keeps the text and shows the API message when it is refused', async () => {
      await open();
      const box = paste('   x');
      await settle();

      await click('Add text');
      http
        .expectOne(`${PROJECT_URL}/documents`)
        .flush(
          { title: 'Rejected', status: 400, detail: 'The text is not valid.' },
          { status: 400, statusText: 'Bad Request' },
        );
      await settle();

      expect(box.value).toBe('   x');
      expect(root.textContent).toContain('The text is not valid.');
    });
  });

  describe('revealing a new row', () => {
    async function openWithOverflowingDocuments(): Promise<ScrollSpy> {
      await open();
      setScrollSize(requireElement(root, 'rm-document-list .body', HTMLElement), 600, 200);
      return vi.spyOn(Element.prototype, 'scrollIntoView');
    }

    function revealedRowButton(scrollIntoView: ScrollSpy): unknown {
      return scrollIntoView.mock.contexts.find(
        (context) =>
          context instanceof HTMLButtonElement && context.dataset['rowKey'] !== undefined,
      );
    }

    it('scrolls the row of an added file into the Documents panel', async () => {
      const scrollIntoView = await openWithOverflowingDocuments();
      const file = new File(['# Scope'], 'scope.md');
      const drop = new Event('drop', { cancelable: true });
      Object.defineProperty(drop, 'dataTransfer', { value: { files: [file] } });

      requireElement(root, 'rm-file-drop-zone .zone', HTMLElement).dispatchEvent(drop);
      http
        .expectOne(`${PROJECT_URL}/documents?fileName=scope.md`)
        .flush(makeDocument({ id: 'doc-2' }));
      await settle();

      expect(revealedRowButton(scrollIntoView)).toBeInstanceOf(HTMLButtonElement);
      scrollIntoView.mockRestore();
    });

    it('scrolls the row of pasted text into the Documents panel', async () => {
      const scrollIntoView = await openWithOverflowingDocuments();
      const box = requireElement(root, 'textarea', HTMLTextAreaElement);
      box.value = '# Scope';
      box.dispatchEvent(new Event('input'));
      await settle();

      await click('Add text');
      http
        .expectOne(`${PROJECT_URL}/documents`)
        .flush(makeDocument({ id: 'doc-2', source: 'Pasted', status: 'Queued' }));
      await settle();

      expect(revealedRowButton(scrollIntoView)).toBeInstanceOf(HTMLButtonElement);
      scrollIntoView.mockRestore();
    });

    it('does not scroll when the Documents panel does not overflow', async () => {
      await open();
      const scrollIntoView = vi.spyOn(Element.prototype, 'scrollIntoView');
      const box = requireElement(root, 'textarea', HTMLTextAreaElement);
      box.value = '# Scope';
      box.dispatchEvent(new Event('input'));
      await settle();

      await click('Add text');
      http
        .expectOne(`${PROJECT_URL}/documents`)
        .flush(makeDocument({ id: 'doc-2', source: 'Pasted', status: 'Queued' }));
      await settle();

      expect(scrollIntoView).not.toHaveBeenCalled();
      scrollIntoView.mockRestore();
    });
  });

  describe('deleting a document', () => {
    it('asks first and says processing stops for a document still being processed', async () => {
      await open([makeDocument({ fileName: 'scope.md', status: 'Chunking' })]);

      await click('Delete scope.md');

      expect(root.textContent).toContain('Delete scope.md?');
      expect(root.textContent).toContain('Processing stops.');
    });

    it('removes the row and announces it when confirmed', async () => {
      await open([makeDocument({ fileName: 'scope.md' })]);
      await click('Delete scope.md');

      dialogButton('Delete').click();
      http
        .expectOne(`${PROJECT_URL}/documents/doc-1`)
        .flush(null, { status: 204, statusText: 'No Content' });
      await settle();

      expect(root.textContent).toContain('Documents (0)');
      expect(root.textContent).toContain(documentDeletedAnnouncement('scope.md'));
    });

    it('keeps the dialog and the row when the delete fails', async () => {
      await open([makeDocument({ fileName: 'scope.md' })]);
      await click('Delete scope.md');

      dialogButton('Delete').click();
      http.expectOne(`${PROJECT_URL}/documents/doc-1`).flush(null, SERVER_ERROR);
      await settle();

      expect(root.textContent).toContain('Delete scope.md?');
      expect(root.textContent).toContain('Documents (1)');
    });

    it('returns focus to the row Delete button on Cancel', async () => {
      await open([makeDocument({ fileName: 'scope.md' })]);
      await click('Delete scope.md');

      dialogButton('Cancel').click();
      await settle();

      expect(document.activeElement?.getAttribute('aria-label')).toBe('Delete scope.md');
    });
  });

  describe('the status region', () => {
    function liveRegion(): HTMLElement {
      return requireElement(root, '.visually-hidden[role="status"]', HTMLElement);
    }

    it('exists before the project loads and is the same element afterwards', async () => {
      create();
      const before = liveRegion();
      http.expectOne(PROJECT_URL).flush(detail());
      http.expectOne(RULES_URL).flush(rules);
      await settle();

      expect(liveRegion()).toBe(before);
    });

    it('speaks every message but shows only successes in the visible panel', async () => {
      await open();
      const announcer = TestBed.inject(DocumentAnnouncer);

      announcer.announce('Created Payments revamp. Add its requirements below.', 'success');
      announcer.announce('scope.md failed: Not UTF-8.');
      await settle();

      expect(liveRegion().textContent).toContain('scope.md failed: Not UTF-8.');
      expect(liveRegion().textContent).toContain('Created Payments revamp.');
      const panel = requireElement(root, '.panel .text', HTMLElement);
      expect(panel.textContent).toContain('Created Payments revamp.');
      expect(panel.textContent).not.toContain('failed');
    });

    it('does not show the green panel for a failure alone', async () => {
      await open();

      TestBed.inject(DocumentAnnouncer).announce('Live progress lost for scope.md.');
      await settle();

      expect(liveRegion().textContent).toContain('Live progress lost for scope.md.');
      expect(root.querySelector('.panel .text')).toBeNull();
    });
  });

  describe('refreshing a document status', () => {
    it('moves focus to the row Delete button once the row follows live progress again', async () => {
      await open([makeDocument({ fileName: 'scope.md', status: 'Ready' })]);
      fixture.debugElement.injector
        .get(DocumentRowsStore)
        .update('doc-1', (row) => ({ ...row, liveProgress: 'lost' }));
      await settle();
      const refresh = button('Refresh status scope.md');
      refresh.focus();

      refresh.click();
      http
        .expectOne(`${PROJECT_URL}/documents/doc-1`)
        .flush(makeDocument({ fileName: 'scope.md', status: 'Ready' }));
      await settle();

      expect(document.activeElement?.getAttribute('aria-label')).toBe('Delete scope.md');
    });
  });

  describe('editing the project', () => {
    it('saves the new name and shows it as the heading', async () => {
      await open();
      await click('Edit project Payments revamp');

      dialogButton('Save').click();
      const request = http.expectOne(PROJECT_URL);
      expect(request.request.method).toBe('PUT');
      request.flush(detail([], { name: 'Renamed' }));
      await settle();

      expect(requireElement(root, 'h1', HTMLHeadingElement).textContent).toBe('Renamed');
      expect(root.querySelector('rm-project-form')).toBeNull();
    });
  });

  describe('leaving the page', () => {
    it('lets the person go when nothing is uploading', async () => {
      await open();

      expect(fixture.componentInstance.canLeave()).toBe(true);
    });

    it('asks first while a file is uploading and stays on Stay', async () => {
      await open();
      rowsStore().append(uploadingRow('u1', 'big.txt', 10));
      await settle();

      const decision = fixture.componentInstance.canLeave();
      await settle();
      expect(root.textContent).toContain('Stop uploading?');
      expect(root.textContent).toContain('big.txt is still uploading.');
      dialogButton('Stay').click();

      expect(await decision).toBe(false);
    });

    it('leaves on Leave and stop uploads', async () => {
      await open();
      rowsStore().append(uploadingRow('u1', 'big.txt', 10));
      await settle();

      const decision = fixture.componentInstance.canLeave();
      await settle();
      dialogButton('Leave and stop uploads').click();

      expect(await decision).toBe(true);
    });

    it('warns the browser before the tab closes only while uploading', async () => {
      await open();
      const event = (): Event => {
        const unload = new Event('beforeunload', { cancelable: true });
        window.dispatchEvent(unload);
        return unload;
      };
      expect(event().defaultPrevented).toBe(false);

      rowsStore().append(uploadingRow('u1', 'big.txt', 10));
      await settle();

      expect(event().defaultPrevented).toBe(true);
    });
  });

  it('empties the shared announcer when the page is destroyed', async () => {
    await open();
    const announcer = TestBed.inject(DocumentAnnouncer);
    announcer.announce('Created Payments revamp.');

    fixture.destroy();

    expect(announcer.message()).toBe('');
  });
});
