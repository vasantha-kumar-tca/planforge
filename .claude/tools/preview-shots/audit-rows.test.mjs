import assert from 'node:assert/strict';
import test from 'node:test';
import { checkBlueprintScrolls, countBodyRows } from './audit-checks.mjs';

const headerRow = { inHeaderGroup: true, cellRoles: ['columnheader', 'columnheader'] };
const bodyRow = { inHeaderGroup: false, cellRoles: ['cell', 'cell'] };
const bodyRows = (count) => Array.from({ length: count }, () => bodyRow);
const scrolling = { scrollRoot: { scrollHeight: 2000, clientHeight: 1000 } };

test('C2 passes for a thead row plus 30 body rows', () => {
  const snapshot = { ...scrolling, tableRows: [headerRow, ...bodyRows(30)] };
  assert.deepEqual(checkBlueprintScrolls(snapshot), []);
});

test('C2 still fails when there are 29 or 31 body rows', () => {
  assert.equal(checkBlueprintScrolls({ ...scrolling, tableRows: [headerRow, ...bodyRows(29)] }).length, 1);
  assert.equal(checkBlueprintScrolls({ ...scrolling, tableRows: [headerRow, ...bodyRows(31)] }).length, 1);
});

test('countBodyRows skips rows in a header group', () => {
  assert.equal(countBodyRows([{ inHeaderGroup: true, cellRoles: ['cell'] }, bodyRow]), 1);
});

test('countBodyRows skips a row made only of columnheader cells outside a header group', () => {
  assert.equal(countBodyRows([{ inHeaderGroup: false, cellRoles: ['columnheader', 'columnheader'] }, bodyRow]), 1);
});

test('countBodyRows keeps a row that mixes a row header with cells', () => {
  assert.equal(countBodyRows([{ inHeaderGroup: false, cellRoles: ['rowheader', 'cell'] }]), 1);
});

test('countBodyRows keeps an empty row and handles no rows', () => {
  assert.equal(countBodyRows([{ inHeaderGroup: false, cellRoles: [] }]), 1);
  assert.equal(countBodyRows([]), 0);
});
