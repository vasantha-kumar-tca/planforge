import { type WordBlock } from '../../models/document-preview.model';

/** `h3` to `h6`: the dialog title is the `h2`, so a document's level 1 sits one level under it. */
export type PreviewHeadingTag = 'h3' | 'h4' | 'h5' | 'h6';

export interface ListItemView {
  readonly text: string;
  /** The list one nesting level deeper under this item, or null. */
  readonly children: ListView | null;
}

export interface ListView {
  readonly kind: 'list';
  readonly ordered: boolean;
  readonly items: readonly ListItemView[];
}

export type WordBlockView =
  | { readonly kind: 'heading'; readonly tag: PreviewHeadingTag; readonly text: string }
  | { readonly kind: 'paragraph'; readonly text: string }
  | ListView
  | {
      readonly kind: 'table';
      readonly rows: readonly (readonly string[])[];
      readonly hasHeaderRow: boolean;
      /** Names the focusable scroll region of the table, for example "Table 2". */
      readonly label: string;
    };

const HEADING_TAGS: readonly PreviewHeadingTag[] = ['h3', 'h4', 'h5', 'h6'];

/** A list while it is being built; items are added, and a deeper list is hung on the last item. */
interface OpenList {
  readonly kind: 'open';
  readonly level: number;
  readonly ordered: boolean;
  readonly items: OpenItem[];
}

interface OpenItem {
  readonly text: string;
  children: OpenList | null;
}

function headingTagOf(level: number | null): PreviewHeadingTag {
  const index = Math.min(Math.max(level ?? 1, 1), HEADING_TAGS.length) - 1;
  return HEADING_TAGS[index] ?? 'h6';
}

function viewOfList(list: OpenList): ListView {
  return {
    kind: 'list',
    ordered: list.ordered,
    items: list.items.map((item) => ({
      text: item.text,
      children: item.children === null ? null : viewOfList(item.children),
    })),
  };
}

/** Drops the open lists that the next item cannot continue: deeper ones, or another kind at its level. */
function continuableLists(stack: readonly OpenList[], level: number, ordered: boolean): OpenList[] {
  const open = [...stack];
  let top = open.at(-1);
  while (
    top !== undefined &&
    (top.level > level || (top.level === level && top.ordered !== ordered))
  ) {
    open.pop();
    top = open.at(-1);
  }
  return open;
}

/**
 * Where a list item goes: into the open list at its level, or into a new list. A deeper item
 * opens a nested list under the last item above it. A bullet next to a numbered item at the same
 * level starts a new list, as Word does. Returns the new stack of open lists, outermost first.
 */
function placeListItem(
  stack: readonly OpenList[],
  block: WordBlock,
  roots: OpenList[],
): OpenList[] {
  const level = block.level ?? 0;
  const ordered = block.ordered === true;
  const item: OpenItem = { text: block.text ?? '', children: null };
  const open = continuableLists(stack, level, ordered);
  const top = open.at(-1);
  if (top?.level === level) {
    top.items.push(item);
    return open;
  }
  const list: OpenList = { kind: 'open', level, ordered, items: [item] };
  const parent = top?.items.at(-1);
  if (parent === undefined) {
    roots.push(list);
  } else {
    parent.children = list;
  }
  open.push(list);
  return open;
}

/**
 * Turns the API's flat blocks into what the template draws. Consecutive list items become one
 * list; anything else between items ends it.
 */
export function wordViewOf(blocks: readonly WordBlock[]): WordBlockView[] {
  const views: (WordBlockView | OpenList)[] = [];
  let stack: OpenList[] = [];
  let tables = 0;

  for (const block of blocks) {
    if (block.kind === 'ListItem') {
      const roots: OpenList[] = [];
      stack = placeListItem(stack, block, roots);
      views.push(...roots);
      continue;
    }
    stack = [];
    if (block.kind === 'Heading') {
      views.push({ kind: 'heading', tag: headingTagOf(block.level), text: block.text ?? '' });
    } else if (block.kind === 'Paragraph') {
      views.push({ kind: 'paragraph', text: block.text ?? '' });
    } else {
      tables += 1;
      views.push({
        kind: 'table',
        rows: block.rows ?? [],
        hasHeaderRow: block.hasHeaderRow === true,
        label: `Table ${tables.toString()}`,
      });
    }
  }
  return views.map((view) => (view.kind === 'open' ? viewOfList(view) : view));
}
