import assert from 'node:assert/strict';
import test from 'node:test';
import { checkRowCentres, flattenCells, isVisuallyHidden, prepareSnapshot } from './audit-checks.mjs';

const cell = (top, bottom) => ({ top, bottom });
const oneLine = (cells) => ({ name: 'tr', cells, display: 'table-row', contentTop: 0, contentHeight: 40, tracks: [], rowGap: 0, alignContent: 'normal' });
// Two lines of 20 px with a 10 px gap: line 1 is 0..20, line 2 is 30..50.
const grid = (cells, overrides = {}) => ({
  name: 'div.row',
  cells,
  display: 'grid',
  contentTop: 0,
  contentHeight: 50,
  tracks: [20, 20],
  rowGap: 10,
  alignContent: 'normal',
  ...overrides,
});
const check = (row) => checkRowCentres({ rows: [row] });

test('one-line row within 1 px passes, at 2 px fails', () => {
  assert.deepEqual(check(oneLine([cell(0, 20), cell(1, 21)])), []);
  const found = check(oneLine([cell(0, 20), cell(2, 22)]));
  assert.equal(found.length, 1);
  assert.match(found[0], /^tr: child centres differ by 2\.0 px$/);
});

test('a row with fewer than two cells passes', () => {
  assert.deepEqual(check(oneLine([])), []);
  assert.deepEqual(check(oneLine([cell(0, 20)])), []);
});

test('a grid with one track is judged as one line', () => {
  assert.equal(check(grid([cell(0, 20), cell(5, 25)], { tracks: [40] })).length, 1);
});

test('two-line grid with each line centred passes', () => {
  assert.deepEqual(check(grid([cell(0, 20), cell(32, 48), cell(5, 15)])), []);
});

test('a cell 2 px off its line fails and the message names the line', () => {
  const found = check(grid([cell(0, 20), cell(32, 48), cell(32, 52)]));
  assert.equal(found.length, 1);
  assert.match(found[0], /line 2/);
});

test('a cell on the first line, 2 px off, names line 1', () => {
  assert.match(check(grid([cell(2, 22)]))[0], /line 1/);
});

test('a cell within 1 px of its line centre passes', () => {
  assert.deepEqual(check(grid([cell(0.5, 20.5)])), []);
});

test('a cell spanning both tracks passes when centred and fails 2 px off', () => {
  assert.deepEqual(check(grid([cell(10, 40)])), []);
  const found = check(grid([cell(12, 42)]));
  assert.equal(found.length, 1);
  assert.match(found[0], /lines 1-2/);
});

test('a cell touching a neighbouring track by 1 px or less stays on its own line', () => {
  assert.deepEqual(check(grid([cell(0, 21)], { rowGap: 0, tracks: [20, 20] })), []);
});

test('align-content center shifts the bands by half the free space', () => {
  const row = grid([cell(10, 30), cell(42, 58)], { contentHeight: 70, alignContent: 'center' });
  assert.deepEqual(check(row), []);
  assert.equal(check({ ...row, alignContent: 'normal' }).length, 2);
});

test('align-content end shifts the bands by all the free space', () => {
  const row = grid([cell(20, 40), cell(52, 68)], { contentHeight: 70, alignContent: 'end' });
  assert.deepEqual(check(row), []);
  assert.equal(check({ ...row, alignContent: 'center' }).length, 2);
});

test('align-content start and stretch do not shift', () => {
  for (const alignContent of ['start', 'stretch']) {
    assert.deepEqual(check(grid([cell(0, 20), cell(32, 48)], { contentHeight: 90, alignContent })), []);
  }
});

test('an unknown align-content value is judged as one line', () => {
  const cells = [cell(0, 20), cell(32, 48)];
  assert.equal(check(grid(cells, { alignContent: 'space-between' })).length, 1);
  assert.deepEqual(check(grid([cell(0, 20), cell(1, 21)], { alignContent: 'space-between' })), []);
});

test('a cell overlapping no track fails', () => {
  const found = check(grid([cell(21, 29)]));
  assert.equal(found.length, 1);
  assert.match(found[0], /overlaps no line/);
});

test('content-box top offsets the bands', () => {
  assert.deepEqual(check(grid([cell(8, 28), cell(40, 56)], { contentTop: 8 })), []);
});

test('inline-grid rows are judged per line', () => {
  assert.deepEqual(check(grid([cell(0, 20), cell(32, 48)], { display: 'inline-grid' })), []);
});

test('rows are judged independently', () => {
  const rows = [grid([cell(0, 20)]), grid([cell(2, 22)])];
  assert.equal(checkRowCentres({ rows }).length, 1);
});

test('a grid cell pushed off line 1 into line 2 is judged against both lines (known limit, ADR 0050)', () => {
  // 15 px off line 1, yet it overlaps line 2 by 5 px, so it counts as spanning and is judged against the combined centre.
  assert.deepEqual(check(grid([cell(15, 35)])), []);
});

const box = (overrides = {}) => ({ width: 1, height: 1, overflowX: 'visible', overflowY: 'visible', clipPath: 'none', ...overrides });

test('a 1x1 box is hidden when clipped by overflow or clip-path', () => {
  assert.equal(isVisuallyHidden(box({ overflowX: 'hidden' })), true);
  assert.equal(isVisuallyHidden(box({ overflowY: 'hidden' })), true);
  assert.equal(isVisuallyHidden(box({ clipPath: 'inset(50%)' })), true);
});

test('a 1x1 box without overflow or clip-path, or a larger clipped box, is not hidden', () => {
  assert.equal(isVisuallyHidden(box()), false);
  assert.equal(isVisuallyHidden(box({ width: 2, overflowX: 'hidden' })), false);
  assert.equal(isVisuallyHidden(box({ height: 2, clipPath: 'inset(50%)' })), false);
});

const leaf = (top, bottom, overrides = {}) => ({ display: 'block', visible: true, rect: { top, bottom, width: 50, height: bottom - top }, children: [], ...overrides });
const rawRow = (overrides = {}) => ({ name: 'tr', display: 'table-row', contentTop: 0, contentHeight: 40, tracks: [], rowGap: 0, alignContent: 'normal', chain: [box({ width: 300, height: 40 })], children: [leaf(0, 20)], ...overrides });

test('prepareSnapshot drops a row that is visually hidden', () => {
  const hidden = rawRow({ chain: [box({ overflowX: 'hidden' })] });
  assert.deepEqual(prepareSnapshot({ rawRows: [hidden, rawRow()] }).rows.map((row) => row.cells.length), [1]);
});

test('prepareSnapshot drops a row whose ancestor is visually hidden', () => {
  const inHidden = rawRow({ chain: [box({ width: 300, height: 40 }), box({ clipPath: 'inset(50%)' })] });
  assert.deepEqual(prepareSnapshot({ rawRows: [inHidden] }).rows, []);
});

test('prepareSnapshot keeps other snapshot fields and replaces rawRows by rows', () => {
  const found = prepareSnapshot({ links: [], rawRows: [rawRow()] });
  assert.deepEqual(found.links, []);
  assert.equal('rawRows' in found, false);
  assert.deepEqual(found.rows[0].cells, [cell(0, 20)]);
  assert.equal('chain' in found.rows[0], false);
});

test('a display: contents child is replaced by its children, recursively', () => {
  const nested = { display: 'contents', visible: false, rect: { top: 0, bottom: 0, width: 0, height: 0 }, children: [leaf(0, 20), { display: 'contents', visible: false, rect: { top: 0, bottom: 0, width: 0, height: 0 }, children: [leaf(32, 48)] }] };
  assert.deepEqual(flattenCells([nested, leaf(5, 15)]), [cell(0, 20), cell(32, 48), cell(5, 15)]);
});

test('a child of at most 1x1 px or not visible is not a cell', () => {
  const tiny = leaf(0, 1, { rect: { top: 0, bottom: 1, width: 1, height: 1 } });
  assert.deepEqual(flattenCells([tiny, leaf(0, 20, { visible: false }), leaf(0, 20)]), [cell(0, 20)]);
});
