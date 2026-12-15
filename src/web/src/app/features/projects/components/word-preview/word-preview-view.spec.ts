import { type WordBlock } from '../../models/document-preview.model';
import { wordViewOf } from './word-preview-view';

const NONE: WordBlock = {
  kind: 'Paragraph',
  text: null,
  level: null,
  ordered: null,
  hasHeaderRow: null,
  rows: null,
};

function heading(text: string, level: number): WordBlock {
  return { ...NONE, kind: 'Heading', text, level };
}
function paragraph(text: string): WordBlock {
  return { ...NONE, kind: 'Paragraph', text };
}
function item(text: string, level: number, ordered: boolean): WordBlock {
  return { ...NONE, kind: 'ListItem', text, level, ordered };
}
function table(rows: string[][], hasHeaderRow: boolean): WordBlock {
  return { ...NONE, kind: 'Table', rows, hasHeaderRow };
}

describe('wordViewOf', () => {
  it.each([
    [1, 'h3'],
    [2, 'h4'],
    [3, 'h5'],
    [4, 'h6'],
    [6, 'h6'],
  ])('maps heading level %s to %s', (level, tag) => {
    expect(wordViewOf([heading('A', level)])).toEqual([{ kind: 'heading', tag, text: 'A' }]);
  });

  it('keeps paragraphs in order', () => {
    expect(wordViewOf([paragraph('a'), paragraph('b')])).toEqual([
      { kind: 'paragraph', text: 'a' },
      { kind: 'paragraph', text: 'b' },
    ]);
  });

  it('groups consecutive items into one list', () => {
    const views = wordViewOf([item('a', 0, false), item('b', 0, false)]);

    expect(views).toEqual([
      {
        kind: 'list',
        ordered: false,
        items: [
          { text: 'a', children: null },
          { text: 'b', children: null },
        ],
      },
    ]);
  });

  it('nests a deeper item under the item above it', () => {
    const views = wordViewOf([item('a', 0, true), item('a1', 1, false), item('b', 0, true)]);

    expect(views).toEqual([
      {
        kind: 'list',
        ordered: true,
        items: [
          {
            text: 'a',
            children: { kind: 'list', ordered: false, items: [{ text: 'a1', children: null }] },
          },
          { text: 'b', children: null },
        ],
      },
    ]);
  });

  it('starts a new list when a bullet follows a numbered item at the same level', () => {
    const views = wordViewOf([item('1', 0, true), item('dot', 0, false)]);

    expect(views.map((view) => view.kind === 'list' && view.ordered)).toEqual([true, false]);
  });

  it('ends a list at any other block', () => {
    const views = wordViewOf([item('a', 0, false), paragraph('x'), item('b', 0, false)]);

    expect(views.map((view) => view.kind)).toEqual(['list', 'paragraph', 'list']);
  });

  it('labels tables by their order and keeps the header flag', () => {
    const views = wordViewOf([table([['h']], true), table([['c']], false)]);

    expect(views).toEqual([
      { kind: 'table', rows: [['h']], hasHeaderRow: true, label: 'Table 1' },
      { kind: 'table', rows: [['c']], hasHeaderRow: false, label: 'Table 2' },
    ]);
  });

  it('returns nothing for no blocks', () => {
    expect(wordViewOf([])).toEqual([]);
  });
});
