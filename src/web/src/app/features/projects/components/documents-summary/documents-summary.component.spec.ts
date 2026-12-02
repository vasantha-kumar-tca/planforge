import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { type DocumentRow } from '../../data-access/document-row';
import { DocumentsSummaryComponent } from './documents-summary.component';

function row(key: string, stage: DocumentRow['stage']): DocumentRow {
  return {
    key,
    documentId: key,
    fileName: `${key}.md`,
    sizeBytes: 10,
    stage,
    percent: null,
    chunkCount: null,
    failureMessage: null,
    retrySource: null,
    liveProgress: 'live',
  };
}

describe('DocumentsSummaryComponent', () => {
  async function items(rows: DocumentRow[]): Promise<string[]> {
    const fixture: ComponentFixture<DocumentsSummaryComponent> =
      TestBed.createComponent(DocumentsSummaryComponent);
    fixture.componentRef.setInput('rows', rows);
    await fixture.whenStable();
    return Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('li')).map((item) =>
      item.textContent.trim(),
    );
  }

  it('counts the documents and the ready ones', async () => {
    expect(await items([row('a', 'ready'), row('b', 'ready')])).toEqual(['2 documents', '2 ready']);
  });

  it('says there are none yet without a processing or failed count', async () => {
    expect(await items([])).toEqual(['0 documents', '0 ready']);
  });

  it('counts every stage before ready as processing', async () => {
    expect(await items([row('a', 'uploading'), row('b', 'chunking'), row('c', 'ready')])).toEqual([
      '3 documents',
      '1 ready',
      '2 processing',
    ]);
  });

  it('flags failed documents with the warning icon', async () => {
    const fixture = TestBed.createComponent(DocumentsSummaryComponent);
    fixture.componentRef.setInput('rows', [row('a', 'ready'), row('b', 'failed')]);
    await fixture.whenStable();

    const failed = (fixture.nativeElement as HTMLElement).querySelector('li.gap');
    expect(failed?.textContent.trim()).toBe('1 failed');
    expect(failed?.querySelector('rm-icon')).not.toBeNull();
  });

  it('marks the ready count with a check icon', async () => {
    const fixture = TestBed.createComponent(DocumentsSummaryComponent);
    fixture.componentRef.setInput('rows', [row('a', 'ready')]);
    await fixture.whenStable();

    const ready = Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('li')).find(
      (item) => item.textContent.trim() === '1 ready',
    );
    expect(ready?.querySelector('rm-icon')).not.toBeNull();
    expect(ready?.classList).not.toContain('gap');
  });
});
