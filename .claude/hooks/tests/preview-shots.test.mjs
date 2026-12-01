import assert from 'node:assert/strict';
import path from 'node:path';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';
import { midScrollY, resolvePreview, selectScrollRoot, shotPlan } from '../../tools/preview-shots/plan.mjs';

const repoRoot = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..', '..', '..');
const existing = 'docs/ux/visual-directions/redesign-a-atlas.html';

test('the plan has 12 unique shots: 3 widths x 2 colour schemes x 2 positions', () => {
  const plan = shotPlan();
  assert.equal(plan.length, 12);
  assert.equal(new Set(plan.map((shot) => shot.fileName)).size, 12);
  assert.deepEqual([...new Set(plan.map((shot) => shot.width))].sort((a, b) => a - b), [390, 1280, 2560]);
  assert.deepEqual([...new Set(plan.map((shot) => shot.colorScheme))].sort(), ['dark', 'light']);
  assert.deepEqual([...new Set(plan.map((shot) => shot.position))].sort(), ['mid', 'top']);
  for (const shot of plan) {
    assert.equal(shot.fileName, `${shot.width}-${shot.colorScheme}-${shot.position}.png`);
    assert.ok(shot.height > 0);
  }
});

test('resolvePreview returns the absolute path of an existing preview', () => {
  assert.equal(resolvePreview(existing, repoRoot), path.join(repoRoot, 'docs', 'ux', 'visual-directions', 'redesign-a-atlas.html'));
  assert.equal(resolvePreview(existing.replaceAll('/', '\\'), repoRoot), resolvePreview(existing, repoRoot));
});

const rejected = {
  missing: undefined,
  empty: '  ',
  'absolute path': path.join(repoRoot, existing),
  'drive path': 'C:/x/docs/ux/visual-directions/a.html',
  'parent segment': 'docs/ux/visual-directions/../visual-directions/redesign-a-atlas.html',
  'outside the folder': 'docs/ux/redesign.md',
  'sibling folder': 'docs/ux/visual-direction/redesign-a-atlas.html',
  'subfolder': 'docs/ux/visual-directions/sub/a.html',
  'not html': 'docs/ux/visual-directions/readme.md',
  'file that does not exist': 'docs/ux/visual-directions/no-such-preview.html',
};

for (const [name, arg] of Object.entries(rejected)) {
  test(`resolvePreview rejects: ${name}`, () => {
    assert.throws(() => resolvePreview(arg, repoRoot), Error);
  });
}

test('midScrollY centres taller pages and is 0 for equal or shorter pages', () => {
  assert.equal(midScrollY(2000, 800), 600);
  assert.equal(midScrollY(2001, 800), 600);
  assert.equal(midScrollY(800, 800), 0);
  assert.equal(midScrollY(500, 800), 0);
});

const fits = { scrollHeight: 800, clientHeight: 800 };
const scroller = { index: 3, area: 1000, overflowY: 'auto', visible: true, scrollHeight: 2000, clientHeight: 700 };

test('selectScrollRoot prefers an explicit data-scroll-root', () => {
  const explicit = { scrollHeight: 3000, clientHeight: 600 };
  const root = selectScrollRoot({ explicit, document: { scrollHeight: 5000, clientHeight: 800 }, inner: [scroller] });
  assert.equal(root.kind, 'explicit');
  assert.equal(root.box, explicit);
});

test('selectScrollRoot uses the window when the document overflows', () => {
  const root = selectScrollRoot({ explicit: null, document: { scrollHeight: 2000, clientHeight: 800 }, inner: [scroller] });
  assert.equal(root.kind, 'window');
});

test('selectScrollRoot picks the largest visible inner scroller', () => {
  const inner = [
    { ...scroller, index: 1, area: 500 },
    { ...scroller, index: 2, area: 9000 },
    { ...scroller, index: 4, area: 99999, visible: false },
    { ...scroller, index: 5, area: 99999, overflowY: 'hidden' },
    { ...scroller, index: 6, area: 99999, scrollHeight: 700 },
  ];
  const root = selectScrollRoot({ explicit: null, document: fits, inner });
  assert.deepEqual([root.kind, root.index], ['inner', 2]);
});

test('selectScrollRoot reports none when nothing overflows', () => {
  const root = selectScrollRoot({ explicit: null, document: fits, inner: [{ ...scroller, scrollHeight: 700 }] });
  assert.equal(root.kind, 'none');
});
