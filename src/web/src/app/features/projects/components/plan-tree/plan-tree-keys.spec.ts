import { toTreeRows, type TreeRowView } from '../../data-access/plan-tree-rows';
import { planVersion } from '../../testing/planning.testing';
import { rowAction } from './plan-tree-keys';

/** E1 > S1.1 > T1, S1.2 (closed); E2 (closed). */
function rows(open: readonly string[] = ['E1', 'S1.1']): TreeRowView[] {
  const plan = planVersion();
  return toTreeRows(plan.epics, plan.tasks, (key) => open.includes(key));
}

function indexOf(list: readonly TreeRowView[], key: string): number {
  return list.findIndex((row) => row.key === key);
}

describe('rowAction', () => {
  const list = rows();

  it('moves Down and Up through the visible rows and stops at the ends', () => {
    expect(rowAction(list, 0, 'ArrowDown', false)).toEqual({ type: 'focusRow', key: 'S1.1' });
    expect(rowAction(list, 1, 'ArrowUp', false)).toEqual({ type: 'focusRow', key: 'E1' });
    expect(rowAction(list, 0, 'ArrowUp', false)).toBeNull();
    expect(rowAction(list, list.length - 1, 'ArrowDown', false)).toBeNull();
  });

  it('jumps to the first and last row with Home and End', () => {
    expect(rowAction(list, 2, 'Home', false)).toEqual({ type: 'focusRow', key: 'E1' });
    expect(rowAction(list, 2, 'End', false)).toEqual({ type: 'focusRow', key: 'E2' });
  });

  it('opens a closed row with Right, and steps into the first child of an open one', () => {
    expect(rowAction(list, indexOf(list, 'S1.2'), 'ArrowRight', false)).toEqual({
      type: 'toggle',
      key: 'S1.2',
    });
    expect(rowAction(list, indexOf(list, 'E1'), 'ArrowRight', false)).toEqual({
      type: 'focusRow',
      key: 'S1.1',
    });
  });

  it('does nothing on Right for an open row without children', () => {
    const empty = rows(['E1', 'S1.1', 'S1.2']);
    const emptied = empty.filter((row) => row.key !== 'T2');
    expect(rowAction(emptied, indexOf(emptied, 'S1.2'), 'ArrowRight', false)).toBeNull();
  });

  it('enters the controls of a task on Right, and of an epic on Ctrl+Right', () => {
    expect(rowAction(list, indexOf(list, 'T1'), 'ArrowRight', false)).toEqual({
      type: 'enterCells',
    });
    expect(rowAction(list, 0, 'ArrowRight', true)).toEqual({ type: 'enterCells' });
  });

  it('closes an open row with Left, otherwise goes to the parent', () => {
    expect(rowAction(list, 0, 'ArrowLeft', false)).toEqual({ type: 'toggle', key: 'E1' });
    expect(rowAction(list, indexOf(list, 'S1.2'), 'ArrowLeft', false)).toEqual({
      type: 'focusRow',
      key: 'E1',
    });
    expect(rowAction(list, indexOf(list, 'T1'), 'ArrowLeft', false)).toEqual({
      type: 'focusRow',
      key: 'S1.1',
    });
    expect(rowAction(list, indexOf(list, 'E2'), 'ArrowLeft', false)).toBeNull();
  });

  it('opens the details with Enter, and the estimate editor with F2 on a task only', () => {
    expect(rowAction(list, 0, 'Enter', false)).toEqual({ type: 'open', key: 'E1' });
    expect(rowAction(list, indexOf(list, 'T1'), 'F2', false)).toEqual({ type: 'edit', key: 'T1' });
    expect(rowAction(list, 0, 'F2', false)).toBeNull();
  });

  it('ignores other keys', () => {
    expect(rowAction(list, 0, 'a', false)).toBeNull();
  });
});
