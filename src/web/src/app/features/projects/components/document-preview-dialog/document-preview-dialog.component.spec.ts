import { TestBed } from '@angular/core/testing';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import {
  PREVIEW_DOWNLOAD_FAILED_MESSAGE,
  PREVIEW_ERROR_HEADING,
  PREVIEW_LOADING_LABEL,
  PREVIEW_NOT_AVAILABLE_HEADING,
} from '../../data-access/document-preview-messages';
import { type DownloadState, type PreviewState } from '../../data-access/document-preview.store';
import { DocumentPreviewDialogComponent } from './document-preview-dialog.component';

describe('DocumentPreviewDialogComponent', () => {
  async function show(
    state: PreviewState,
    options: { canDownload?: boolean; downloadState?: DownloadState } = {},
  ): Promise<{ host: HTMLElement; component: DocumentPreviewDialogComponent }> {
    const fixture = TestBed.createComponent(DocumentPreviewDialogComponent);
    fixture.componentRef.setInput('open', true);
    fixture.componentRef.setInput('fileName', 'scope.docx');
    fixture.componentRef.setInput('state', state);
    fixture.componentRef.setInput('canDownload', options.canDownload ?? true);
    fixture.componentRef.setInput('downloadState', options.downloadState ?? 'idle');
    await fixture.whenStable();
    const host = fixture.nativeElement as HTMLElement;
    return { host, component: fixture.componentInstance };
  }

  function downloadButton(host: HTMLElement): HTMLButtonElement | undefined {
    return [...host.querySelectorAll('button')].find((b) => b.textContent.includes('Download'));
  }

  it('titles the dialog with the file name', async () => {
    const { host } = await show({ kind: 'loading' });

    expect(host.querySelector('h2')?.textContent).toContain('scope.docx');
  });

  it('shows a loading status while opening', async () => {
    const { host } = await show({ kind: 'loading' }, { canDownload: false });

    expect(host.querySelector('[role="status"]')?.textContent).toContain(PREVIEW_LOADING_LABEL);
  });

  it('shows Word content', async () => {
    const { host } = await show({
      kind: 'word',
      preview: {
        isTruncated: false,
        blocks: [
          {
            kind: 'Paragraph',
            text: 'Hello',
            level: null,
            ordered: null,
            hasHeaderRow: null,
            rows: null,
          },
        ],
      },
    });

    expect(host.querySelector('rm-word-preview')?.textContent).toContain('Hello');
  });

  it('shows plain text', async () => {
    const { host } = await show({ kind: 'text', preview: { text: 'notes', isTruncated: false } });

    expect(host.querySelector('rm-text-preview')?.textContent).toContain('notes');
  });

  it('says a missing file is not available', async () => {
    const { host } = await show({ kind: 'notAvailable' }, { canDownload: false });

    expect(host.textContent).toContain(PREVIEW_NOT_AVAILABLE_HEADING);
  });

  it('gives the reason a file is not supported', async () => {
    const { host } = await show({ kind: 'unsupported', message: 'Slides cannot be previewed.' });

    expect(host.textContent).toContain('Slides cannot be previewed.');
  });

  it('offers to try again after an error', async () => {
    const { host, component } = await show({ kind: 'error' });
    const retried = vi.fn();
    component.retried.subscribe(retried);

    expect(host.textContent).toContain(PREVIEW_ERROR_HEADING);
    host.querySelectorAll('button').forEach((button) => {
      if (button.textContent.includes('Try again')) {
        button.click();
      }
    });

    expect(retried).toHaveBeenCalledOnce();
  });

  it('shows Download only when the file can be downloaded', async () => {
    const withIt = await show({ kind: 'text', preview: { text: 'a', isTruncated: false } });
    expect(downloadButton(withIt.host)).toBeDefined();

    const without = await show({ kind: 'notAvailable' }, { canDownload: false });
    expect(downloadButton(without.host)).toBeUndefined();
  });

  it('reports Download and Close presses', async () => {
    const { host, component } = await show({ kind: 'error' });
    const downloaded = vi.fn();
    const closed = vi.fn();
    component.downloaded.subscribe(downloaded);
    component.closed.subscribe(closed);

    downloadButton(host)?.click();
    requireElement(host, '[data-initial-focus]', HTMLButtonElement).click();

    expect(downloaded).toHaveBeenCalledOnce();
    expect(closed).toHaveBeenCalledOnce();
  });

  it('shows a busy Download while downloading', async () => {
    const { host } = await show({ kind: 'error' }, { downloadState: 'busy' });

    expect(downloadButton(host)?.getAttribute('aria-disabled')).toBe('true');
  });

  it('alerts when the download failed', async () => {
    const { host } = await show({ kind: 'error' }, { downloadState: 'failed' });

    expect(host.querySelector('.download-error')?.textContent).toContain(
      PREVIEW_DOWNLOAD_FAILED_MESSAGE,
    );
  });
});
