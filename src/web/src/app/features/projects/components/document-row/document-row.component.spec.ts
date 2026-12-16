import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { type DocumentRow, rowFromDocument, uploadingRow } from '../../data-access/document-row';
import { document } from '../../testing/projects.testing';
import { DocumentRowComponent } from './document-row.component';

describe('DocumentRowComponent', () => {
  interface Rendered {
    readonly fixture: ComponentFixture<DocumentRowComponent>;
    readonly root: HTMLElement;
  }

  async function render(row: DocumentRow): Promise<Rendered> {
    const fixture = TestBed.createComponent(DocumentRowComponent);
    fixture.componentRef.setInput('row', row);
    await fixture.whenStable();
    const root = fixture.nativeElement as HTMLElement;
    return { fixture, root };
  }

  function buttonLabels(root: HTMLElement): (string | null)[] {
    return Array.from(root.querySelectorAll('button')).map((button) =>
      button.getAttribute('aria-label'),
    );
  }

  it('renders a table row with the name as its row header', async () => {
    const { root } = await render(rowFromDocument(document({ fileName: 'scope.md' })));

    expect(root.getAttribute('role')).toBe('row');
    expect(requireElement(root, 'th[scope=row]', HTMLElement).textContent.trim()).toBe('scope.md');
    expect(root.querySelectorAll('td')).toHaveLength(3);
  });

  it('shows Delete as an icon button named after the file, with the other actions as text', async () => {
    const { root } = await render({ ...rowFromDocument(document()), liveProgress: 'lost' });

    const trash = requireElement(root, '[data-action=delete]', HTMLButtonElement);
    expect(trash.getAttribute('aria-label')).toBe('Delete scope.md');
    expect(trash.textContent.trim()).toBe('Delete scope.md');
    expect(trash.querySelector('rm-icon')).not.toBeNull();
    expect(
      requireElement(root, '[data-action=refresh]', HTMLButtonElement).textContent.trim(),
    ).toBe('Refresh status');
  });

  it('reports the row key when Preview is pressed', async () => {
    const { fixture, root } = await render(rowFromDocument(document({ id: 'd1' })));
    const keys: string[] = [];
    fixture.componentInstance.previewRequested.subscribe((key) => keys.push(key));

    requireElement(root, '[data-action=preview]', HTMLButtonElement).click();

    expect(keys).toEqual(['d1']);
  });

  it('shows an upload with Cancel only', async () => {
    const { root } = await render(uploadingRow('u1', 'big.txt', 10));

    expect(root.textContent).toContain('big.txt');
    expect(root.textContent).toContain('Uploading');
    expect(buttonLabels(root)).toEqual(['Cancel upload big.txt']);
  });

  it('shows a ready document with Preview and Delete, and no chunk count', async () => {
    const { root } = await render(rowFromDocument(document({ chunkCount: 12 })));

    expect(root.textContent).toContain('Ready');
    expect(root.textContent).not.toContain('chunk');
    expect(buttonLabels(root)).toEqual(['Preview scope.md', 'Delete scope.md']);
  });

  it('lets a long file name break after an underscore, a dot or a hyphen', async () => {
    const fixture = TestBed.createComponent(DocumentRowComponent);
    const fileName = 'payments_revamp-scope.v2.md';
    fixture.componentRef.setInput('row', rowFromDocument(document({ fileName })));
    await fixture.whenStable();
    const name = requireElement(fixture.nativeElement as HTMLElement, 'th', HTMLElement);

    expect(name.textContent.trim()).toBe(fileName);
    expect(name.querySelectorAll('wbr')).toHaveLength(5);
    expect(Array.from(name.querySelectorAll('span')).map((span) => span.textContent)).toEqual([
      'payments_',
      'revamp-',
      'scope.',
      'v2.',
      'md',
    ]);
  });

  it('renders a file name that looks like markup as plain text', async () => {
    const hostile = '<img src=x onerror=alert(1)>.md';

    const { root } = await render(rowFromDocument(document({ fileName: hostile })));

    expect(root.textContent).toContain(hostile);
    expect(root.querySelector('img')).toBeNull();
  });

  it('renders a failure message that looks like markup as plain text', async () => {
    const failed = document({
      status: 'Failed',
      failure: { code: 'X', message: '<b>bold</b> reason' },
    });

    const { root } = await render(rowFromDocument(failed));

    expect(root.textContent).toContain('<b>bold</b> reason');
    expect(root.querySelector('b')).toBeNull();
  });

  it('shows the reason a document failed', async () => {
    const failed = document({ status: 'Failed', failure: { code: 'X', message: 'Not UTF-8.' } });

    const { root } = await render(rowFromDocument(failed));

    expect(root.textContent).toContain('Not UTF-8.');
  });

  it('says the live progress was lost and offers Refresh status before Delete', async () => {
    const { root } = await render({ ...rowFromDocument(document()), liveProgress: 'lost' });

    expect(root.querySelector('.live-note')?.textContent).toContain('Live progress lost');
    expect(buttonLabels(root)).toEqual([
      'Preview scope.md',
      'Refresh status scope.md',
      'Delete scope.md',
    ]);
  });

  it('shows the busy label on Refresh status while checking', async () => {
    const { root } = await render({ ...rowFromDocument(document()), liveProgress: 'refreshing' });

    expect(
      requireElement(root, '[data-action="refresh"]', HTMLButtonElement).textContent,
    ).toContain('Refreshing…');
  });

  it('includes the visible busy label in the accessible name of Refresh status', async () => {
    const { root } = await render({ ...rowFromDocument(document()), liveProgress: 'refreshing' });

    const name = requireElement(root, '[data-action="refresh"]', HTMLButtonElement).getAttribute(
      'aria-label',
    );
    expect(name).toBe('Refreshing… scope.md');
  });

  it('shows the size of a stored document in its own cell', async () => {
    const { root } = await render(rowFromDocument(document({ sizeBytes: 18_740 })));

    expect(requireElement(root, '.size', HTMLElement).textContent).toBe('18.3 KB');
  });

  it('shows the size of the file while it uploads', async () => {
    const { root } = await render(uploadingRow('u1', 'big.txt', 512));

    expect(requireElement(root, '.size', HTMLElement).textContent).toBe('512 bytes');
  });

  it.each([
    ['cancel', 'cancelUploadRequested'],
    ['retry', 'retryUploadRequested'],
    ['remove', 'removeRequested'],
    ['refresh', 'refreshStatusRequested'],
    ['delete', 'deleteRequested'],
  ] as const)('emits the row key when %s is pressed', async (action, outputName) => {
    const row: DocumentRow =
      action === 'cancel'
        ? uploadingRow('k1', 'a.txt', 10)
        : action === 'retry' || action === 'remove'
          ? {
              ...uploadingRow('k1', 'a.txt', 10),
              stage: 'failed',
              retrySource: { kind: 'text', text: 'x' },
            }
          : { ...rowFromDocument(document()), key: 'k1', liveProgress: 'lost' };
    const { fixture, root } = await render(row);
    const emitted = vi.fn();
    fixture.componentInstance[outputName].subscribe(emitted);

    requireElement(root, `[data-action="${action}"]`, HTMLButtonElement).click();

    expect(emitted).toHaveBeenCalledWith('k1');
  });
});
