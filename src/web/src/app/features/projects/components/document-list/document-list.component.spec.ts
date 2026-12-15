import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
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
    const root = fixture.nativeElement as HTMLElement;
    window.document.body.append(root);
    await fixture.whenStable();
    return { fixture, root };
  }

  afterEach(() => {
    window.document.body.replaceChildren();
  });

  it('renders a table with a caption, column headers and one row per document', async () => {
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
  });

  it('keeps the explicit table roles the narrow grid layout needs', async () => {
    const { root } = await render([rowFromDocument(makeDocument({ id: 'a' }))]);

    expect(root.querySelector('table')?.getAttribute('role')).toBe('table');
    expect(root.querySelector('thead')?.getAttribute('role')).toBe('rowgroup');
    expect(root.querySelector('tbody')?.getAttribute('role')).toBe('rowgroup');
    expect(root.querySelectorAll('tr[role="row"]')).toHaveLength(2);
    expect(root.querySelectorAll('td[role="cell"]')).toHaveLength(3);
  });

  it('puts the actions column header in a visually hidden label', async () => {
    const { root } = await render([rowFromDocument(makeDocument({ id: 'a' }))]);

    const actions = Array.from(root.querySelectorAll('thead th')).at(-1);

    expect(actions?.querySelector('.visually-hidden')?.textContent.trim()).toBe('Actions');
    expect(actions?.getAttribute('scope')).toBe('col');
  });

  it('names every row action after its document so the buttons stay distinguishable', async () => {
    const { root } = await render([
      rowFromDocument(makeDocument({ id: 'a', fileName: 'a.md' })),
      rowFromDocument(makeDocument({ id: 'b', fileName: 'b.md' })),
    ]);

    const names = Array.from(root.querySelectorAll('tbody button')).map((button) =>
      button.getAttribute('aria-label'),
    );

    expect(names).toEqual(['Preview a.md', 'Delete a.md', 'Preview b.md', 'Delete b.md']);
  });

  it('keeps the upload progress bar announced inside the stage cell', async () => {
    const { root } = await render([uploadingRow('k1', 'a.txt', 10)]);

    const bar = requireElement(root, 'tbody td progress', HTMLProgressElement);

    expect(bar.getAttribute('aria-label')).toBeTruthy();
  });

  it('forwards a row button as an output with the row key', async () => {
    const { fixture, root } = await render([rowFromDocument(makeDocument({ id: 'a' }))]);
    const deleted = vi.fn();
    fixture.componentInstance.deleteRequested.subscribe(deleted);

    requireElement(root, '[data-action="delete"]', HTMLButtonElement).click();

    expect(deleted).toHaveBeenCalledWith('a');
  });

  it('scrolls a row into view without moving focus', async () => {
    const { fixture, root } = await render([rowFromDocument(makeDocument({ id: 'a' }))]);
    const scrollIntoView = vi.spyOn(Element.prototype, 'scrollIntoView');
    const before = window.document.activeElement;

    fixture.componentInstance.reveal('a');

    expect(scrollIntoView.mock.contexts).toContain(
      requireElement(root, 'button[data-row-key="a"]', HTMLButtonElement),
    );
    expect(window.document.activeElement).toBe(before);
    scrollIntoView.mockRestore();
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
      requireElement(root, '[data-action="preview"]', HTMLButtonElement),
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
