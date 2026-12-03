import { type TreeRowView } from '../../data-access/plan-tree-rows';

/** What a key does while a row of the tree grid has focus (row mode). */
export type RowAction =
  | { readonly type: 'focusRow'; readonly key: string }
  | { readonly type: 'toggle'; readonly key: string }
  | { readonly type: 'open'; readonly key: string }
  | { readonly type: 'edit'; readonly key: string }
  | { readonly type: 'enterCells' };

function focusRow(row: TreeRowView | undefined): RowAction | null {
  return row === undefined ? null : { type: 'focusRow', key: row.key };
}

function rightOf(
  rows: readonly TreeRowView[],
  index: number,
  row: TreeRowView,
  ctrl: boolean,
): RowAction | null {
  if (ctrl || !row.expandable) {
    return { type: 'enterCells' };
  }
  if (!row.expanded) {
    return { type: 'toggle', key: row.key };
  }
  const next = rows.at(index + 1);
  return next?.parentKey === row.key ? focusRow(next) : null;
}

function leftOf(rows: readonly TreeRowView[], row: TreeRowView): RowAction | null {
  if (row.expandable && row.expanded) {
    return { type: 'toggle', key: row.key };
  }
  return focusRow(rows.find((candidate) => candidate.key === row.parentKey));
}

/** The keys that only move between rows, each with the row it lands on (none at the ends). */
const MOVES: Readonly<
  Partial<Record<string, (rows: readonly TreeRowView[], index: number) => TreeRowView | undefined>>
> = {
  ArrowDown: (rows, index) => rows.at(index + 1),
  ArrowUp: (rows, index) => (index === 0 ? undefined : rows.at(index - 1)),
  Home: (rows) => rows.at(0),
  End: (rows) => rows.at(-1),
};

/**
 * The WAI-ARIA treegrid keys in row mode (docs/ux/plan-hierarchy.md, section 5.1): Up, Down, Home
 * and End move between the visible rows; Right opens a closed row, steps into an open one or
 * enters the row's controls; Left closes an open row or goes to the parent; Enter opens the
 * details; F2 edits a task's estimate. `null` means the key is not ours.
 */
export function rowAction(
  rows: readonly TreeRowView[],
  index: number,
  key: string,
  ctrl: boolean,
): RowAction | null {
  const row = rows.at(index);
  if (row === undefined) {
    return null;
  }
  const move = MOVES[key];
  if (move !== undefined) {
    return focusRow(move(rows, index));
  }
  switch (key) {
    case 'ArrowRight':
      return rightOf(rows, index, row, ctrl);
    case 'ArrowLeft':
      return leftOf(rows, row);
    case 'Enter':
      return { type: 'open', key: row.key };
    case 'F2':
      return row.kind === 'task' ? { type: 'edit', key: row.key } : null;
    default:
      return null;
  }
}
