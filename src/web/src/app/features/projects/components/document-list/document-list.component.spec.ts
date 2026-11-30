import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { setViewport } from '../../../../shared/ui/testing/viewport.testing';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { setScrollSize } from '../../../../shared/ui/testing/resize-observer.testing';
import { type DocumentRow, rowFromDocument, uploadingRow } from '../../data-access/document-row';
import { document as makeDocument } from '../../testing/projects.testing';
import { DocumentListComponent } from './document-list.component';

describe('DocumentListComponent', () => {
  interface Rendered {
    readonly fixture: ComponentFixture<DocumentListComponent>;
    readonly root: HTMLElement;
  }

  async function render(rows: readonly DocumentRow[]): Promise<Rendered> {
    const fixture = TestBed.createComponent(DocumentListComponent);
    fixture.componentRef.setInput('rows', rows);
    fixture.componentRef.setInput('headingId', 'documents-heading');
    const root = fixture.nativeElement as HTMLElement;
    window.document.body.append(root);
    await fixture.whenStable();
    return { fixture, root };
  }

  afterEach(() => {
    window.document.body.replaceChildren();
    setViewport('narrow');
  });

  describe('in a fit panel', () => {
    it('puts the heading in the panel header, outside the scrolling body', async () => {
      const { root } = await render([rowFromDocument(makeDocument({ id: 'a' }))]);

      const panel = requireElement(root, 'rm-fit-panel', HTMLElement);

      expect(requireElement(panel, '.header h2', HTMLElement).id).toBe('documents-heading');
      expect(panel.querySelector('.body h2')).toBeNull();
      expect(requireElement(panel, '.body', HTMLElement).hasAttribute('tabindex')).toBe(false);
    });

    it('scrolls a row into view without moving focus when the body overflows', async () => {
      const { fixture, root } = await render([rowFromDocument(makeDocument({ id: 'a' }))]);
      setScrollSize(requireElement(root, '.body', HTMLElement), 600, 200);
      const scrollIntoView = vi.spyOn(Element.prototype, 'scrollIntoView');
      const before = window.document.activeElement;

      fixture.componentInstance.reveal('a');

      const button = requireElement(root, 'button[data-row-key="a"]', HTMLButtonElement);
      expect(scrollIntoView.mock.contexts).toContain(button);
      expect(window.document.activeElement).toBe(before);
      scrollIntoView.mockRestore();
    });

    it('does not scroll when the body does not overflow', async () => {
      const { fixture } = await render([rowFromDocument(makeDocument({ id: 'a' }))]);
      const scrollIntoView = vi.spyOn(Element.prototype, 'scrollIntoView');

      fixture.componentInstance.reveal('a');

      expect(scrollIntoView).not.toHaveBeenCalled();
      scrollIntoView.mockRestore();
    });
  });

  describe('at 600px and wider', () => {
    beforeEach(() => {
      setViewport('wide');
    });

    it('renders a data table with a caption, column headers and one row per document', async () => {
      const { root } = await render([
        rowFromDocument(makeDocument({ id: 'a', fileName: 'a.md' })),
        rowFromDocument(makeDocument({ id: 'b', fileName: 'b.md' })),
      ]);

      expect(root.querySelector('caption')?.textContent.trim()).toBe(
        'Documents with size and processing stage',
      );
      expect(
        Array.from(root.querySelectorAll('thead th')).map((cell) => cell.textContent.trim()),
      ).toEqual(['Name', 'Size', 'Stage', 'Actions']);
      expect(
        Array.from(root.querySelectorAll('tbody th[scope="row"]')).map((cell) =>
          cell.textContent.trim(),
        ),
      ).toEqual(['a.md', 'b.md']);
      expect(root.querySelector('td.numeric')).not.toBeNull();
      expect(root.querySelector('ul')).toBeNull();
    });

    it('uses quiet row actions and keeps focusAction working', async () => {
      const { fixture, root } = await render([rowFromDocument(makeDocument({ id: 'a' }))]);

      fixture.componentInstance.focusAction('a', 'delete');

      const button = requireElement(root, 'button[data-action="delete"]', HTMLButtonElement);
      expect(button.classList.contains('quiet')).toBe(true);
      expect(window.document.activeElement).toBe(button);
    });

    it('names every row action after its document so the table buttons stay distinguishable', async () => {
      const { root } = await render([
        rowFromDocument(makeDocument({ id: 'a', fileName: 'a.md' })),
        rowFromDocument(makeDocument({ id: 'b', fileName: 'b.md' })),
      ]);

      const names = Array.from(root.querySelectorAll('tbody button')).map((button) =>
        button.getAttribute('aria-label'),
      );

      expect(names).toHaveLength(2);
      expect(names[0]).toContain('a.md');
      expect(names[1]).toContain('b.md');
    });

    it('keeps the upload progress bar announced inside the stage cell', async () => {
      const { root } = await render([uploadingRow('k1', 'a.txt', 10)]);

      const bar = requireElement(root, 'tbody td progress', HTMLProgressElement);

      expect(bar.getAttribute('aria-label')).toBeTruthy();
    });

    it('puts the actions column header in a visually hidden label', async () => {
      const { root } = await render([rowFromDocument(makeDocument({ id: 'a' }))]);

      const actions = Array.from(root.querySelectorAll('thead th')).at(-1);

      expect(actions?.querySelector('.visually-hidden')?.textContent.trim()).toBe('Actions');
      expect(actions?.getAttribute('scope')).toBe('col');
    });
  });

  describe('below 600px', () => {
    it('renders a labelled list of records with secondary buttons and no table', async () => {
      const { root } = await render([rowFromDocument(makeDocument({ id: 'a', fileName: 'a.md' }))]);

      expect(root.querySelector('table')).toBeNull();
      expect(root.querySelector('ul')?.getAttribute('aria-labelledby')).toBe('documents-heading');
      expect(
        requireElement(root, 'button[data-action="delete"]', HTMLButtonElement).classList.contains(
          'quiet',
        ),
      ).toBe(false);
    });
  });

  it('moves focus to the heading when the layout swaps while focus is in the list', async () => {
    setViewport('wide');
    const { fixture, root } = await render([rowFromDocument(makeDocument({ id: 'a' }))]);
    fixture.componentInstance.focusAction('a', 'delete');

    setViewport('narrow');
    await fixture.whenStable();

    expect(window.document.activeElement).toBe(root.querySelector('h2'));
  });

  it('leaves focus alone when the layout swaps while focus is elsewhere', async () => {
    setViewport('wide');
    const { fixture } = await render([rowFromDocument(makeDocument({ id: 'a' }))]);

    setViewport('narrow');
    await fixture.whenStable();

    expect(window.document.activeElement).toBe(window.document.body);
  });

  it('says there are no documents yet', async () => {
    const { root } = await render([]);

    expect(root.querySelector('h2')?.textContent.trim()).toBe('Documents (0)');
    expect(root.textContent).toContain(
      'No documents yet. Use Add requirements to upload a file or paste text.',
    );
    expect(root.querySelector('ul')).toBeNull();
  });

  it('counts the documents in the heading and labels the list with it', async () => {
    const { root } = await render([
      rowFromDocument(makeDocument({ id: 'a', fileName: 'a.md' })),
      rowFromDocument(makeDocument({ id: 'b', fileName: 'b.md' })),
    ]);

    expect(root.querySelector('h2')?.textContent.trim()).toBe('Documents (2)');
    expect(root.querySelector('h2')?.id).toBe('documents-heading');
    expect(root.querySelector('ul')?.getAttribute('aria-labelledby')).toBe('documents-heading');
    expect(root.querySelectorAll('li')).toHaveLength(2);
  });

  it('forwards a row button as an output with the row key', async () => {
    const { fixture, root } = await render([rowFromDocument(makeDocument({ id: 'a' }))]);
    const deleted = vi.fn();
    fixture.componentInstance.deleteRequested.subscribe(deleted);

    requireElement(root, '[data-action="delete"]', HTMLButtonElement).click();

    expect(deleted).toHaveBeenCalledWith('a');
  });

  it('focuses a named button, or the first button, of a row', async () => {
    const lost: DocumentRow = {
      ...rowFromDocument(makeDocument({ id: 'a' })),
      liveProgress: 'lost',
    };
    const { fixture, root } = await render([lost]);

    fixture.componentInstance.focusAction('a', 'delete');
    expect(window.document.activeElement).toBe(
      requireElement(root, '[data-action="delete"]', HTMLButtonElement),
    );

    fixture.componentInstance.focusFirstAction('a');
    expect(window.document.activeElement).toBe(
      requireElement(root, '[data-action="refresh"]', HTMLButtonElement),
    );
  });

  it('does nothing for a row that is not in the list', async () => {
    const { fixture } = await render([]);

    expect(() => {
      fixture.componentInstance.focusFirstAction('missing');
    }).not.toThrow();
  });

  it('hands focus from Cancel upload to Delete when the upload becomes a stored document', async () => {
    const { fixture, root } = await render([uploadingRow('k1', 'a.txt', 10)]);
    requireElement(root, '[data-action="cancel"]', HTMLButtonElement).focus();

    const stored: DocumentRow = { ...rowFromDocument(makeDocument({ id: 'd1' })), key: 'k1' };
    fixture.componentRef.setInput('rows', [stored]);
    await fixture.whenStable();

    expect(window.document.activeElement).toBe(
      requireElement(root, '[data-action="delete"]', HTMLButtonElement),
    );
  });

  it('hands focus from Cancel upload to Remove when the upload failed before being stored', async () => {
    const { fixture, root } = await render([uploadingRow('k1', 'a.txt', 10)]);
    requireElement(root, '[data-action="cancel"]', HTMLButtonElement).focus();

    fixture.componentRef.setInput('rows', [
      { ...uploadingRow('k1', 'a.txt', 10), stage: 'failed' },
    ]);
    await fixture.whenStable();

    expect(window.document.activeElement).toBe(
      requireElement(root, '[data-action="remove"]', HTMLButtonElement),
    );
  });
});
