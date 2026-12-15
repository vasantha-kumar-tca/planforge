import { HttpErrorResponse, HttpResponse } from '@angular/common/http';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { FileDownload } from '../../../../core/files/file-download';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { DocumentPreviewStore } from '../../data-access/document-preview.store';
import { ProjectsApiService } from '../../data-access/projects-api.service';
import { type DocumentPreview } from '../../models/document-preview.model';
import { PROJECT_ID } from '../../testing/projects.testing';
import { DocumentPreviewHostComponent } from './document-preview-host.component';

const TARGET = { projectId: PROJECT_ID, documentId: 'd1', fileName: 'scope.txt' };

const textPreview: DocumentPreview = {
  documentId: 'd1',
  fileName: 'scope.txt',
  kind: 'Text',
  word: null,
  text: { text: 'Users sign in.', isTruncated: false },
};

describe('DocumentPreviewHostComponent', () => {
  const api = {
    getDocumentPreview: vi.fn(),
    getDocumentFile: vi.fn(),
  };
  const save = vi.fn();
  let store: DocumentPreviewStore;
  let fixture: ComponentFixture<DocumentPreviewHostComponent>;

  beforeEach(() => {
    api.getDocumentPreview.mockReset().mockReturnValue(of(textPreview));
    api.getDocumentFile
      .mockReset()
      .mockReturnValue(of(new HttpResponse({ body: new Blob(['x']) })));
    save.mockReset();
    TestBed.configureTestingModule({
      providers: [
        DocumentPreviewStore,
        { provide: ProjectsApiService, useValue: api },
        { provide: FileDownload, useValue: { save } },
      ],
    });
    store = TestBed.inject(DocumentPreviewStore);
    fixture = TestBed.createComponent(DocumentPreviewHostComponent);
    document.body.append(fixture.nativeElement as HTMLElement);
  });

  afterEach(() => {
    document.body.replaceChildren();
  });

  function dialog(): HTMLElement {
    return requireElement(
      fixture.nativeElement as HTMLElement,
      'rm-document-preview-dialog',
      HTMLElement,
    );
  }

  function buttonNamed(name: string): HTMLButtonElement {
    const found = Array.from(dialog().querySelectorAll('button')).find(
      (candidate) => candidate.textContent.trim() === name,
    );
    if (found === undefined) {
      throw new Error(`No button named ${name}.`);
    }
    return found;
  }

  it('keeps the dialog closed until the store opens a document', async () => {
    await fixture.whenStable();

    expect(dialog().querySelector('dialog')?.open).toBe(false);
  });

  it('shows the document the store opened, under its file name', async () => {
    await store.open(TARGET);
    await fixture.whenStable();

    expect(dialog().querySelector('dialog')?.open).toBe(true);
    expect(dialog().textContent).toContain('scope.txt');
    expect(dialog().textContent).toContain('Users sign in.');
  });

  it('closes the store when Close is pressed', async () => {
    await store.open(TARGET);
    await fixture.whenStable();

    buttonNamed('Close').click();
    await fixture.whenStable();

    expect(store.isOpen()).toBe(false);
    expect(dialog().querySelector('dialog')?.open).toBe(false);
  });

  it('retries the read when Try again is pressed after a failure', async () => {
    api.getDocumentPreview.mockReturnValueOnce(
      throwError(() => new HttpErrorResponse({ status: 500 })),
    );
    await store.open(TARGET);
    await fixture.whenStable();

    buttonNamed('Try again').click();
    await fixture.whenStable();

    expect(api.getDocumentPreview).toHaveBeenCalledTimes(2);
    expect(dialog().textContent).toContain('Users sign in.');
  });

  it('saves the original when Download is pressed', async () => {
    await store.open(TARGET);
    await fixture.whenStable();

    buttonNamed('Download').click();

    await vi.waitFor(() => {
      expect(save).toHaveBeenCalledOnce();
    });
  });
});
