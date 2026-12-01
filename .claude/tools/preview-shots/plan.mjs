// Pure planning for the preview screenshots (ADR 0034): which file may be shot, and which 12 shots to take.
// No Playwright import, so the tests run without the tool installed.
import fs from 'node:fs';
import path from 'node:path';

export const previewFolder = 'docs/ux/visual-directions';

const viewports = [
  { width: 390, height: 844 },
  { width: 1280, height: 800 },
  { width: 2560, height: 1440 },
];
const colorSchemes = ['light', 'dark'];
const positions = ['top', 'mid'];

/** Absolute path of a preview file given as a repo-relative argument, or throws when it is not allowed. */
export function resolvePreview(arg, repoRoot) {
  if (typeof arg !== 'string' || arg.trim() === '') {
    throw new Error('Pass the preview file, e.g. docs/ux/visual-directions/<name>.html');
  }
  const normalized = arg.trim().replaceAll('\\', '/');
  if (path.isAbsolute(normalized) || /^[A-Za-z]:/.test(normalized)) {
    throw new Error(`Use a repo-relative path, not an absolute one: ${arg}`);
  }
  if (normalized.split('/').includes('..')) {
    throw new Error(`Path must not contain "..": ${arg}`);
  }
  if (!normalized.startsWith(`${previewFolder}/`) || normalized.slice(previewFolder.length + 1).includes('/')) {
    throw new Error(`The file must be directly inside ${previewFolder}/: ${arg}`);
  }
  if (!normalized.endsWith('.html')) {
    throw new Error(`The file must end in .html: ${arg}`);
  }
  const absolute = path.resolve(repoRoot, normalized);
  if (!fs.existsSync(absolute)) {
    throw new Error(`File not found: ${arg}`);
  }
  return absolute;
}

/** The 12 shots: 3 widths x 2 colour schemes x 2 scroll positions. */
export function shotPlan() {
  return colorSchemes.flatMap((colorScheme) =>
    viewports.flatMap(({ width, height }) =>
      positions.map((position) => ({
        width,
        height,
        colorScheme,
        position,
        fileName: `${width}-${colorScheme}-${position}.png`,
      })),
    ),
  );
}

/** Scroll offset that shows the middle of the page; 0 when the page does not scroll. */
export function midScrollY(scrollHeight, viewportHeight) {
  return Math.max(0, Math.floor((scrollHeight - viewportHeight) / 2));
}

const overflows = (box) => box.scrollHeight > box.clientHeight;

/**
 * Picks the element to scroll for the mid shot. Input is a snapshot taken in the page:
 * { explicit: box|null, document: box, inner: [{ index, area, overflowY, visible, scrollHeight, clientHeight }] }
 * where box = { scrollHeight, clientHeight }. Returns { kind: 'explicit'|'window'|'inner'|'none', index?, box }.
 */
export function selectScrollRoot(snapshot) {
  if (snapshot.explicit) return { kind: 'explicit', box: snapshot.explicit };
  if (overflows(snapshot.document)) return { kind: 'window', box: snapshot.document };
  const scrollers = snapshot.inner
    .filter((el) => el.visible && ['auto', 'scroll'].includes(el.overflowY) && overflows(el))
    .sort((a, b) => b.area - a.area);
  if (scrollers.length > 0) return { kind: 'inner', index: scrollers[0].index, box: scrollers[0] };
  return { kind: 'none', box: snapshot.document };
}
