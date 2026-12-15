import assert from 'node:assert/strict';
import { test } from 'node:test';
import { checkFocusRings, checkLinkDecoration } from './audit-checks.mjs';

const ring = { name: 'E1 Epic', outlineStyle: 'solid', outlineWidth: '2px', boxShadow: 'none' };
const noRing = { name: 'Plan', outlineStyle: 'none', outlineWidth: '0px', boxShadow: 'none' };

test('passes when the control keeps its ring and the code-focused heading has none', () => {
  assert.deepEqual(checkFocusRings({ control: ring, heading: noRing }), []);
});

test('fails when a tabindex -1 control loses its ring', () => {
  assert.equal(checkFocusRings({ control: { ...ring, outlineStyle: 'none', outlineWidth: '0px' }, heading: noRing }).length, 1);
});

test('fails when a code-focused heading draws a ring', () => {
  assert.equal(checkFocusRings({ control: ring, heading: ring }).length, 1);
});

test('ignores pages without either target', () => {
  assert.deepEqual(checkFocusRings(undefined), []);
  assert.deepEqual(checkFocusRings({ control: null, heading: null }), []);
});

test('C5 reports focus-ring violations from the snapshot', () => {
  const links = { rest: [], hover: null, focus: null };
  assert.equal(checkLinkDecoration({ links, focusRings: { control: ring, heading: ring } }).length, 1);
  assert.deepEqual(checkLinkDecoration({ links }), []);
});
