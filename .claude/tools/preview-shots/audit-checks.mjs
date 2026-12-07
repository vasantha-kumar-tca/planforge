// Pure layout checks C1-C11 of the browser audit (ADR 0036, plan ux-redesign section 5).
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
  if (width <= narrowWidth) return ['C10'];
  const ids = ['C1', 'C3', 'C4', 'C5', 'C6', 'C7', 'C8', 'C11', 'axe'];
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
    const found = [];
    const alpha = parseAlpha(el.background);
    if (alpha !== 1) found.push(`${el.name}: sticky background alpha is ${alpha ?? 'unknown'} (${el.background}), expected 1`);
    if (el.backdropFilter && el.backdropFilter !== 'none') found.push(`${el.name}: backdrop-filter ${el.backdropFilter}`);
    return found;
  });
}

/** C4: the children of a row have centre lines within 1 px of each other. */
export function checkRowCentres(s) {
  return s.rows.flatMap((row) => {
    if (row.centres.length < 2) return [];
    const spread = Math.max(...row.centres) - Math.min(...row.centres);
    return spread > centreTolerancePx ? [`${row.name}: child centres differ by ${spread.toFixed(1)} px`] : [];
  });
}

const underlined = (decoration) => String(decoration ?? '').includes('underline');

/**
 * C5: links have no underline at rest and an underline on hover and on keyboard focus.
 * Sidebar nav links are exempt (product decision): they signal state by fill and the focus ring, never an underline.
 */
export function checkLinkDecoration(s) {
  const found = s.links.rest.filter((link) => !link.inSidebarNav && underlined(link.decoration)).map((link) => `${link.name}: underlined at rest`);
  if (s.links.hover && !underlined(s.links.hover.decoration)) found.push(`${s.links.hover.name}: no underline on hover`);
  if (s.links.focus && !underlined(s.links.focus.decoration)) found.push(`${s.links.focus.name}: no underline on focus`);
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
  const unknown = (routes ?? []).filter((route) => !knownPaths.includes(route));
  if (unknown.length > 0) throw new Error(`Unknown route(s): ${unknown.join(', ')}. Known: ${knownPaths.join(', ')}`);
  return { baseUrl: url.origin, routes: routes ?? knownPaths };
}
