// Pure layout checks C1-C12 of the browser audit (ADR 0036, plan ux-redesign section 5).
// Input is a plain snapshot taken in the page by audit-app.mjs; output is a list of violation strings.
// No Playwright and no I/O, so `node --test` runs these without a browser.

export const widths = [320, 390, 1280, 1920, 2560];
export const colorSchemes = ['light', 'dark'];
export const allowedFontWeights = ['400', '600'];
export const maxFontSizes = 4;
export const blueprintRowCount = 30;
export const centreTolerancePx = 1;
export const wcagTags = ['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa'];
export const blockingImpacts = ['serious', 'critical'];

const narrowWidth = 320;
const phoneWidth = 390;
const wideFrom = 1280;
const blueprintScrollWidth = 2560;

/** Which checks apply to a page: 320 px is for C10 only; C9 needs 1280+, C2 the Blueprint at 2560. */
export function applicableChecks(width, routeKind) {
  if (width <= narrowWidth) return ['C10', 'C12'];
  const ids = ['C1', 'C3', 'C4', 'C5', 'C6', 'C7', 'C8', 'C11', 'C12', 'axe'];
  if (width <= phoneWidth) ids.push('C10');
  if (width >= wideFrom) ids.push('C9');
  if (width === blueprintScrollWidth && routeKind === 'blueprint') ids.push('C2');
  return ids;
}

/** Alpha channel (0..1) of a computed CSS colour, or null when it cannot be read. */
export function parseAlpha(color) {
  const value = String(color ?? '')
    .trim()
    .toLowerCase();
  if (value === 'transparent') return 0;
  if (!/^(rgb|rgba|hsl|hsla|color|oklab|oklch|lab|lch|hwb)\(/.test(value)) return null;
  const slash = /\/\s*([\d.]+)(%?)\s*\)$/.exec(value);
  const legacy = /^rgba?\(\s*[\d.]+\s*,\s*[\d.]+\s*,\s*[\d.]+\s*,\s*([\d.]+)(%?)\s*\)$/.exec(value);
  const match = slash ?? legacy;
  if (!match) return 1;
  const alpha = Number(match[1]) / (match[2] === '%' ? 100 : 1);
  return Number.isFinite(alpha) ? alpha : null;
}

const heightOverflows = (box) => box.scrollHeight > box.clientHeight + 1;

/** C1: exactly one [data-scroll-root], and the document itself does not scroll. */
export function checkOneScrollRoot(s) {
  const found = [];
  if (s.scrollRootCount !== 1) found.push(`expected exactly 1 [data-scroll-root], found ${s.scrollRootCount}`);
  if (heightOverflows(s.document)) {
    found.push(`the document scrolls (scrollHeight ${s.document.scrollHeight} > clientHeight ${s.document.clientHeight})`);
  }
  return found;
}

/**
 * Body rows of a table. A row is a header row when it sits in a thead or header rowgroup (`inHeaderGroup`)
 * or when every cell is a columnheader (`cellRoles`), so both markup and ARIA-only headers are skipped.
 * `rows` is [{ inHeaderGroup: boolean, cellRoles: string[] }] taken in the page.
 */
export function countBodyRows(rows) {
  const onlyColumnHeaders = (row) => row.cellRoles.length > 0 && row.cellRoles.every((role) => role === 'columnheader');
  return rows.filter((row) => !row.inHeaderGroup && !onlyColumnHeaders(row)).length;
}

/** C2: the Blueprint table has 30 body rows (header row excluded) and its scroll root scrolls at 2560x1440. */
export function checkBlueprintScrolls(s) {
  const found = [];
  const bodyRows = s.tableRows ? countBodyRows(s.tableRows) : s.tableRowCount;
  if (bodyRows !== blueprintRowCount) found.push(`expected ${blueprintRowCount} table body rows, found ${bodyRows}`);
  if (!s.scrollRoot) found.push('no scroll root to scroll');
  else if (!heightOverflows(s.scrollRoot)) {
    found.push(`scroll root does not scroll (scrollHeight ${s.scrollRoot.scrollHeight} <= clientHeight ${s.scrollRoot.clientHeight})`);
  }
  return found;
}

/** C3: sticky and fixed surfaces are fully opaque and have no backdrop-filter. */
export function checkStickySurfaces(s) {
  return s.stickies.flatMap((el) => {
    if (el.inTooltipOverlay) return []; // the icon-button tooltip's positioned wrappers hold a .tooltip; any other popover or overlay is checked
    const found = [];
    const alpha = parseAlpha(el.background);
    if (alpha !== 1) found.push(`${el.name}: sticky background alpha is ${alpha ?? 'unknown'} (${el.background}), expected 1`);
    if (el.backdropFilter && el.backdropFilter !== 'none') found.push(`${el.name}: backdrop-filter ${el.backdropFilter}`);
    return found;
  });
}

const tinyPx = 1;
const isTiny = (box) => box.width <= tinyPx && box.height <= tinyPx;

/** A visually hidden box (sr-only style): at most 1x1 px and clipped by overflow or clip-path. */
export function isVisuallyHidden({ width, height, overflowX, overflowY, clipPath }) {
  const clipped = overflowX === 'hidden' || overflowY === 'hidden' || (clipPath !== undefined && clipPath !== 'none');
  return isTiny({ width, height }) && clipped;
}

/** Cells of a row from a plain tree of { display, visible, rect: { top, bottom, width, height }, children }. */
export function flattenCells(children) {
  return children.flatMap((child) => {
    if (child.display === 'contents') return flattenCells(child.children ?? []);
    if (!child.visible || isTiny(child.rect)) return [];
    return [{ top: child.rect.top, bottom: child.rect.bottom }];
  });
}

/** Turns the in-page rawRows into the rows C4 judges: drops rows that are or sit in a hidden box, flattens cells. */
export function prepareSnapshot(snapshot) {
  const { rawRows = [], ...rest } = snapshot;
  const rows = rawRows
    .filter((row) => !row.chain.some(isVisuallyHidden))
    .map(({ chain, children, ...row }) => ({ ...row, cells: flattenCells(children) }));
  return { ...rest, rows };
}

const centreOf = (box) => (box.top + box.bottom) / 2;
const gridDisplays = ['grid', 'inline-grid'];

/** Free space shift of the tracks inside the content box; null for an align-content value the audit does not model. */
function trackShift(row, freeSpace) {
  switch (row.alignContent) {
    case 'normal':
    case 'start':
    case 'stretch':
      return 0;
    case 'center':
      return freeSpace / 2;
    case 'end':
      return freeSpace;
    default:
      return null;
  }
}

/** Vertical bands of a grid row's lines, or null when the row is judged as one line. */
function lineBands(row) {
  const tracks = row.tracks ?? [];
  if (!gridDisplays.includes(row.display) || tracks.length < 2) return null;
  const gap = row.rowGap ?? 0;
  const used = tracks.reduce((sum, size) => sum + size, 0) + gap * (tracks.length - 1);
  const shift = trackShift(row, row.contentHeight - used);
  if (shift === null) return null;
  let top = row.contentTop + shift;
  return tracks.map((size) => {
    const band = { top, bottom: top + size };
    top += size + gap;
    return band;
  });
}

function checkLines(row, bands) {
  return row.cells.flatMap((cell) => {
    const hit = bands.flatMap((band, index) => (Math.min(cell.bottom, band.bottom) - Math.max(cell.top, band.top) > centreTolerancePx ? [index] : []));
    if (hit.length === 0) return [`${row.name}: child overlaps no line`];
    const first = hit[0];
    const last = hit[hit.length - 1];
    const offset = Math.abs(centreOf(cell) - (bands[first].top + bands[last].bottom) / 2);
    const label = first === last ? `line ${first + 1}` : `lines ${first + 1}-${last + 1}`;
    return offset > centreTolerancePx ? [`${row.name}: ${label}: child centre is ${offset.toFixed(1)} px off the line centre`] : [];
  });
}

function checkOneLine(row) {
  if (row.cells.length < 2) return [];
  const centres = row.cells.map(centreOf);
  const spread = Math.max(...centres) - Math.min(...centres);
  return spread > centreTolerancePx ? [`${row.name}: child centres differ by ${spread.toFixed(1)} px`] : [];
}

/**
 * C4: the cells of a row are centred within 1 px. A one-line row compares its cells with each other;
 * a multi-line grid row (ADR 0050) compares each cell with the centre of the line (or lines) it sits on.
 * Cells are [{ top, bottom }]; a row is { name, cells, display, contentTop, contentHeight, tracks, rowGap, alignContent }.
 */
export function checkRowCentres(s) {
  return s.rows.flatMap((row) => {
    const bands = lineBands(row);
    return bands ? checkLines(row, bands) : checkOneLine(row);
  });
}

const underlined = (decoration) => String(decoration ?? '').includes('underline');

const hasFocusRing = (focus) => {
  const outline = focus.outlineStyle !== undefined && focus.outlineStyle !== 'none' && parseFloat(focus.outlineWidth) !== 0;
  const shadow = focus.boxShadow !== undefined && focus.boxShadow !== 'none';
  return outline || shadow;
};

/**
 * C5 (design-system "Links and navigation text"): links and navigation text are never underlined, at rest, on hover
 * or on keyboard focus. Hover must still show something (a colour or background change against `hover.before`), and
 * focus must show the global focus ring (outline or box-shadow). `hover` and `focus` are the probed link or null.
 * hover: { name, decoration, color, background, before: { color, background } }
 * focus: { name, decoration, outlineStyle, outlineWidth, boxShadow }
 * Also runs checkFocusRings on s.focusRings (absent when the page has no tabindex="-1" button or heading).
 */
export function checkLinkDecoration(s) {
  const { rest, hover, focus } = s.links;
  const found = rest.filter((link) => underlined(link.decoration)).map((link) => `${link.name}: underlined at rest`);
  if (hover) {
    if (underlined(hover.decoration)) found.push(`${hover.name}: underlined on hover`);
    const unchanged = hover.before && hover.color === hover.before.color && hover.background === hover.before.background;
    if (unchanged) found.push(`${hover.name}: hover shows no change (colour and background unchanged)`);
  }
  if (focus) {
    if (underlined(focus.decoration)) found.push(`${focus.name}: underlined on focus`);
    if (!hasFocusRing(focus)) found.push(`${focus.name}: no focus ring on focus (outline and box-shadow are none)`);
  }
  return found.concat(checkFocusRings(s.focusRings));
}

/**
 * Part of C5: a roving-focus control (tabindex="-1" button) keeps its ring when focused by keyboard (WCAG 2.4.7),
 * while a heading focused from code (tabindex="-1") draws none. focusRings: { control, heading }, each null or
 * { name, outlineStyle, outlineWidth, boxShadow }.
 */
export function checkFocusRings(focusRings) {
  if (!focusRings) return [];
  const found = [];
  const { control, heading } = focusRings;
  if (control && !hasFocusRing(control)) found.push(`${control.name}: tabindex="-1" control has no focus ring on keyboard focus`);
  if (heading && heading.outlineStyle !== 'none') found.push(`${heading.name}: code-focused heading draws a focus ring (outline-style ${heading.outlineStyle})`);
  return found;
}

/** C6: every icon-only button has an accessible name and a tooltip. */
export function checkIconButtons(s) {
  return s.iconButtons.flatMap((button) => {
    const found = [];
    if (!button.accessibleName) found.push(`${button.name}: icon button has no accessible name`);
    if (!button.hasTooltip) found.push(`${button.name}: icon button has no tooltip`);
    return found;
  });
}

/** C7: no details or summary elements. */
export function checkNoDetails(s) {
  return s.detailsCount > 0 ? [`${s.detailsCount} details/summary element(s) found`] : [];
}

/** C8: at most four computed font sizes, and only weights 400 and 600. */
export function checkTypeScale(s) {
  const found = [];
  const sizes = [...new Set(s.fontSizes)];
  if (sizes.length > maxFontSizes) found.push(`${sizes.length} font sizes (max ${maxFontSizes}): ${sizes.join(', ')}`);
  const weights = [...new Set(s.fontWeights)].filter((weight) => !allowedFontWeights.includes(weight));
  if (weights.length > 0) found.push(`font weights other than ${allowedFontWeights.join('/')}: ${weights.join(', ')}`);
  return found;
}

/** C9: the "Reviewed" and "Technology" column headers are not truncated. */
export function checkHeadersNotTruncated(s) {
  return s.headers.filter((header) => header.truncated).map((header) => `header "${header.text}" is truncated`);
}

/** C10: no horizontal overflow of the document or the scroll root. */
export function checkNoHorizontalOverflow(s) {
  const found = [];
  if (s.document.scrollWidth > s.document.clientWidth) {
    found.push(`document overflows horizontally (${s.document.scrollWidth} > ${s.document.clientWidth})`);
  }
  if (s.scrollRoot && s.scrollRoot.scrollWidth > s.scrollRoot.clientWidth) {
    found.push(`scroll root overflows horizontally (${s.scrollRoot.scrollWidth} > ${s.scrollRoot.clientWidth})`);
  }
  return found;
}

/** C11: no role="alert" error states on a fixture page. */
export function checkNoAlerts(s) {
  return s.alerts.map((text) => `role="alert" present: ${text || '(empty)'}`);
}

/**
 * Points to probe with elementFromPoint, all inside the rounded box: the four corners inset so they fall inside the
 * border-radius arc (an inset of radius * (1 - 1/sqrt 2) reaches the arc; 0.3 * radius plus 1 px is just inside it),
 * and the four edge midpoints. A point on a rounded corner itself would hit whatever lies behind the box.
 */
export function overlayProbePoints(rect, radius = 0) {
  const inset = 1 + 0.3 * Math.max(0, radius);
  const midX = (rect.left + rect.right) / 2;
  const midY = (rect.top + rect.bottom) / 2;
  return [
    [rect.left + inset, rect.top + inset],
    [rect.right - inset, rect.top + inset],
    [rect.right - inset, rect.bottom - inset],
    [rect.left + inset, rect.bottom - inset],
    [midX, rect.top + 1],
    [rect.right - 1, midY],
    [midX, rect.bottom - 1],
    [rect.left + 1, midY],
  ];
}

/**
 * C12: every visible overlay (.tooltip) lies inside the viewport, and the element found at each probe point inside it
 * (overlayProbePoints: inset corners and edge midpoints) is the overlay itself, so a clipped or covered tooltip fails.
 * `overlays` is [{ name, rect, viewport, pointsHit }]: rect { left, top, right, bottom }, viewport { width, height },
 * pointsHit one boolean per probe point, taken in the page with elementFromPoint.
 */
export function checkOverlayVisible(s) {
  return (s.overlays ?? []).flatMap(({ name, rect, viewport, pointsHit }) => {
    const found = [];
    const inside = rect.left >= 0 && rect.top >= 0 && rect.right <= viewport.width && rect.bottom <= viewport.height;
    if (!inside) found.push(`${name}: outside the viewport (left ${rect.left}, top ${rect.top}, right ${rect.right}, bottom ${rect.bottom}; viewport ${viewport.width}x${viewport.height})`);
    const covered = pointsHit.filter((hit) => !hit).length;
    if (covered > 0) found.push(`${name}: clipped or covered, ${covered} of ${pointsHit.length} probe points do not hit it`);
    return found;
  });
}

/** axe-core: serious and critical WCAG 2.2 AA violations. `violations` is axe's result list. */
export function checkAxe(violations) {
  return (violations ?? [])
    .filter((violation) => blockingImpacts.includes(violation.impact))
    .map((violation) => {
      const first = violation.nodes?.[0]?.target?.join(' ') ?? '?';
      return `${violation.id} (${violation.impact}, ${violation.nodes?.length ?? 0} node(s)), e.g. ${first}`;
    });
}

export const checkFunctions = {
  C1: checkOneScrollRoot,
  C2: checkBlueprintScrolls,
  C3: checkStickySurfaces,
  C4: checkRowCentres,
  C5: checkLinkDecoration,
  C6: checkIconButtons,
  C7: checkNoDetails,
  C8: checkTypeScale,
  C9: checkHeadersNotTruncated,
  C10: checkNoHorizontalOverflow,
  C11: checkNoAlerts,
  C12: checkOverlayVisible,
};

/** Runs the applicable checks on one snapshot. Returns [{ check, violations }] for every check that ran. */
export function runChecks(snapshot, width, routeKind) {
  return applicableChecks(width, routeKind).map((check) => ({
    check,
    violations: check === 'axe' ? checkAxe(snapshot.axeViolations) : checkFunctions[check](snapshot),
  }));
}

/**
 * Readable report. `pages` is [{ route, width, scheme, results: [{check, violations}] }].
 * One line per violation, then the warnings, then a summary line.
 */
export function formatReport(pages, warnings = []) {
  const lines = [];
  let failed = 0;
  let ran = 0;
  for (const page of pages) {
    for (const result of page.results) {
      ran += 1;
      for (const violation of result.violations) {
        failed += 1;
        lines.push(`FAIL ${result.check} ${page.route} ${page.width} ${page.scheme}: ${violation}`);
      }
    }
  }
  for (const warning of warnings) lines.push(`warning: ${warning}`);
  lines.push(
    failed === 0
      ? `PASS: ${ran} checks on ${pages.length} pages`
      : `FAILED: ${failed} violation(s) in ${ran} checks on ${pages.length} pages`,
  );
  return lines.join('\n');
}

export const hasFailures = (pages) => pages.some((page) => page.results.some((result) => result.violations.length > 0));

/** Parses `[baseUrl] [--routes a,b]` (also `--routes=a,b`). Throws a readable error on bad input. */
export function parseArgs(argv, knownPaths) {
  let baseUrl = 'http://localhost:4200';
  let routes = null;
  for (let i = 0; i < argv.length; i += 1) {
    const arg = argv[i];
    if (arg === '--routes' || arg.startsWith('--routes=')) {
      const value = arg === '--routes' ? argv[++i] : arg.slice('--routes='.length);
      if (!value) throw new Error('--routes needs a comma-separated list, e.g. --routes /projects,/skills');
      routes = value
        .split(',')
        .map((route) => route.trim())
        .filter(Boolean);
    } else if (arg.startsWith('--')) {
      throw new Error(`Unknown option: ${arg}`);
    } else {
      baseUrl = arg;
    }
  }
  let url;
  try {
    url = new URL(baseUrl);
  } catch {
    throw new Error(`Base URL is not a URL: ${baseUrl}`);
  }
  if (!['http:', 'https:'].includes(url.protocol)) throw new Error(`Base URL must be http or https: ${baseUrl}`);
  const resolved = (routes ?? []).map((route) => ({ route, path: resolveRoute(route, knownPaths) }));
  const unknown = resolved.filter((entry) => entry.path === null).map((entry) => entry.route);
  if (unknown.length > 0) throw new Error(`Unknown route(s): ${unknown.join(', ')}. Known: ${knownPaths.join(', ')}`);
  return { baseUrl: url.origin, routes: routes ? [...new Set(resolved.map((entry) => entry.path))] : knownPaths };
}

/**
 * Git Bash (MSYS) rewrites a leading `/` argument into a Windows path, so a route may also be given
 * without the slash (`projects`) or by fixture name, the part after `#` (`swap-suggestions`).
 */
function resolveRoute(route, knownPaths) {
  if (knownPaths.includes(route)) return route;
  if (knownPaths.includes(`/${route}`)) return `/${route}`;
  return knownPaths.find((known) => known.split('#')[1] === route) ?? null;
}
