import { TestBed } from '@angular/core/testing';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { DocumentPreviewStore } from '../../data-access/document-preview.store';
import { rowFromDocument, uploadingRow } from '../../data-access/document-row';
import { DocumentRowsStore } from '../../data-access/document-rows.store';
import { PROJECT_ID, document } from '../../testing/projects.testing';
import { ViewDocumentsMenuComponent } from './view-documents-menu.component';

describe('ViewDocumentsMenuComponent', () => {
  const open = vi.fn<DocumentPreviewStore['open']>();
  let rows: DocumentRowsStore;

  beforeEach(() => {
    open.mockReset();
    open.mockResolvedValue();
    TestBed.configureTestingModule({
      providers: [DocumentRowsStore, { provide: DocumentPreviewStore, useValue: { open } }],
    });
    rows = TestBed.inject(DocumentRowsStore);
  });

  async function render(): Promise<{ host: HTMLElement; settle: () => Promise<void> }> {
    const fixture = TestBed.createComponent(ViewDocumentsMenuComponent);
    fixture.componentRef.setInput('projectId', PROJECT_ID);
    await fixture.whenStable();
    return { host: fixture.nativeElement as HTMLElement, settle: () => fixture.whenStable() };
  }

  it('is hidden while no document is stored', async () => {
    const { host } = await render();

    expect(host.querySelector('button')).toBeNull();
  });

  it('is hidden when the only row is a local upload', async () => {
    rows.append(uploadingRow('u1', 'a.txt', 10));

    const { host } = await render();

    expect(host.querySelector('button')).toBeNull();
  });

  it('lists stored documents and opens the picked one', async () => {
    rows.replaceAll([
      rowFromDocument(document({ id: 'd1', fileName: 'scope.pdf' })),
      rowFromDocument(document({ id: 'd2', fileName: 'notes.md' })),
    ]);
    const { host, settle } = await render();

    requireElement(host, 'button', HTMLButtonElement).click();
    await settle();
    const items = [...host.querySelectorAll('[role="menuitem"]')];
    expect(items.map((item) => item.textContent.trim())).toEqual(['scope.pdf', 'notes.md']);
    (items[1] as HTMLElement).click();

    expect(open).toHaveBeenCalledWith({
      projectId: PROJECT_ID,
      documentId: 'd2',
      fileName: 'notes.md',
    });
  });
});
