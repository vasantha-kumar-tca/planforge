import { TestBed } from '@angular/core/testing';
import {
  PREVIEW_NO_TEXT_MESSAGE,
  PREVIEW_TRUNCATED_NOTE,
} from '../../data-access/document-preview-messages';
import { type WordBlock } from '../../models/document-preview.model';
import { WordPreviewComponent } from './word-preview.component';

const NONE: WordBlock = {
  kind: 'Paragraph',
  text: null,
  level: null,
  ordered: null,
  hasHeaderRow: null,
  rows: null,
};

describe('WordPreviewComponent', () => {
  async function show(blocks: WordBlock[], isTruncated = false): Promise<HTMLElement> {
    const fixture = TestBed.createComponent(WordPreviewComponent);
    fixture.componentRef.setInput('blocks', blocks);
    fixture.componentRef.setInput('isTruncated', isTruncated);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  it('draws headings, paragraphs and nested lists with real elements', async () => {
    const host = await show([
      { ...NONE, kind: 'Heading', text: 'Scope', level: 1 },
      { ...NONE, text: 'Intro' },
      { ...NONE, kind: 'ListItem', text: 'One', level: 0, ordered: true },
      { ...NONE, kind: 'ListItem', text: 'Sub', level: 1, ordered: false },
    ]);

    expect(host.querySelector('h3')?.textContent).toBe('Scope');
    expect(host.querySelector('p.paragraph')?.textContent).toBe('Intro');
    expect(host.querySelector('ol > li > ul > li')?.textContent).toContain('Sub');
  });

  it('draws a table in a labelled scroll region with column headers', async () => {
    const host = await show([
      {
        ...NONE,
        kind: 'Table',
        rows: [
          ['Name', 'Hours'],
          ['A', '4'],
        ],
        hasHeaderRow: true,
      },
    ]);

    expect(host.querySelector('[aria-label="Table 1"]')).not.toBeNull();
    expect([...host.querySelectorAll('th')].map((cell) => cell.getAttribute('scope'))).toEqual([
      'col',
      'col',
    ]);
    expect(host.querySelectorAll('td').length).toBe(2);
  });

  it('uses plain cells when the table has no header row', async () => {
    const host = await show([{ ...NONE, kind: 'Table', rows: [['a']], hasHeaderRow: false }]);

    expect(host.querySelector('th')).toBeNull();
  });

  it('shows markup in the document as text', async () => {
    const host = await show([{ ...NONE, text: '<img src=x onerror=alert(1)>' }]);

    expect(host.querySelector('img')).toBeNull();
    expect(host.textContent).toContain('<img src=x onerror=alert(1)>');
  });

  it('notes truncation', async () => {
    const host = await show([{ ...NONE, text: 'a' }], true);

    expect(host.textContent).toContain(PREVIEW_TRUNCATED_NOTE);
  });

  it('says there is no text for an empty document', async () => {
    const host = await show([]);

    expect(host.textContent).toContain(PREVIEW_NO_TEXT_MESSAGE);
  });
});
