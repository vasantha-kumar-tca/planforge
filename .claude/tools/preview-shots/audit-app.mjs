// Layout audit of the running Angular app in a real browser (ADR 0036). The app is served by you
// (`npm start` in src/web, or any build on a URL); /api/** is answered from audit-fixtures.mjs.
// Usage: node .claude/tools/preview-shots/audit-app.mjs [baseUrl=http://localhost:4200] [--routes projects,skills]
// Routes may be written without the leading slash (Git Bash rewrites it) or by fixture name (swap-suggestions).
// `--running` (or AUDIT_RUNNING=1) audits Pass B: the planning run is running and shows its live external calls.
// Exit 0 = all checks pass, 1 = violations, 2 = could not run (usage, app unreachable, no browser).
// Uses the installed Edge, else Chrome, through playwright-core. Never downloads a browser.
import fs from 'node:fs';
import { createRequire } from 'node:module';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { auditRoutes, fixtureFor, routeKindFor, scenarioFor } from './audit-fixtures.mjs';
import { selectScrollRoot } from './plan.mjs';
import { colorSchemes, formatReport, hasFailures, overlayProbePoints, parseArgs, prepareSnapshot, runChecks, wcagTags, widths } from './audit-checks.mjs';

const toolDir = path.dirname(fileURLToPath(import.meta.url));
const LaunchTimeoutMs = 30_000;
const ReachTimeoutMs = 5_000;
const LoadTimeoutMs = 20_000;
const SettleTimeoutMs = 5_000;
const AxeTimeoutMs = 60_000;
const SettleMs = 400;
const runningFlag = '--running';
const running = process.env.AUDIT_RUNNING === '1' || process.argv.includes(runningFlag);
const channels = ['msedge', 'chrome'];
const viewportHeights = { 320: 700, 390: 844, 1280: 800, 1920: 1080, 2560: 1440 };

function fail(message, code = 2) {
  process.stderr.write(`${message}\n`);
  process.exit(code);
}

let args;
try {
  args = parseArgs(process.argv.slice(2).filter((arg) => arg !== runningFlag), auditRoutes.map((route) => route.path));
} catch (error) {
  fail(error.message);
}

let chromium;
let axeSource;
try {
  ({ chromium } = await import('playwright-core'));
  axeSource = fs.readFileSync(createRequire(import.meta.url).resolve('axe-core/axe.min.js'), 'utf8');
} catch {
  fail('Dependencies are missing. Run: npm ci --prefix .claude/tools/preview-shots');
}

try {
  await fetch(args.baseUrl, { signal: AbortSignal.timeout(ReachTimeoutMs) });
} catch {
  fail(`The app is not reachable at ${args.baseUrl}. Start it first (npm start in src/web) or pass its URL.`);
}

async function launchBrowser() {
  for (const channel of channels) {
    try {
      return await chromium.launch({ channel, timeout: LaunchTimeoutMs });
    } catch {
      // try the next channel
    }
  }
  return fail(`No browser found. Install Microsoft Edge or Google Chrome (tried channels: ${channels.join(', ')}).`);
}

function withTimeout(promise, ms, label) {
  let timer;
  const timeout = new Promise((_, reject) => {
    timer = setTimeout(() => reject(new Error(`${label} timed out after ${ms} ms`)), ms);
  });
  return Promise.race([promise, timeout]).finally(() => clearTimeout(timer));
}

// Runs in the page: reads plain numbers only. The row decisions (hidden rows, cell flattening) are pure
// functions in audit-checks.mjs, applied in Node by prepareSnapshot after page.evaluate returns.
function collectSnapshot() {
  const visible = (el) => {
    const style = getComputedStyle(el);
    const rect = el.getBoundingClientRect();
    return style.display !== 'none' && style.visibility !== 'hidden' && rect.width > 0 && rect.height > 0;
  };
  const describe = (el) => {
    const id = el.id ? `#${el.id}` : '';
    const text = (el.getAttribute('aria-label') || el.textContent || '').trim().replace(/\s+/g, ' ').slice(0, 30);
    return `${el.tagName.toLowerCase()}${id}${text ? ` "${text}"` : ''}`;
  };
  const box = (el) => ({
    scrollHeight: el.scrollHeight,
    clientHeight: el.clientHeight,
    scrollWidth: el.scrollWidth,
    clientWidth: el.clientWidth,
  });
  const nameOf = (el) => {
    const labelledBy = (el.getAttribute('aria-labelledby') || '')
      .split(/\s+/)
      .map((id) => document.getElementById(id)?.textContent || '')
      .join(' ');
    const alt = el.querySelector('img[alt]')?.getAttribute('alt') || '';
    return (el.getAttribute('aria-label') || labelledBy || el.textContent || alt || el.getAttribute('title') || '').trim();
  };
  const all = [...document.body.querySelectorAll('*')].filter(visible);
  const scrollRoots = document.querySelectorAll('[data-scroll-root]');
  const stickies = all
    .filter((el) => ['sticky', 'fixed'].includes(getComputedStyle(el).position))
    .map((el) => ({
      name: describe(el),
      background: getComputedStyle(el).backgroundColor,
      backdropFilter: getComputedStyle(el).backdropFilter,
      inTooltipOverlay: Boolean(el.closest('.tooltip-hit-area, .tooltip') || el.querySelector('.tooltip')),
    }));
  const sizeOf = (el) => {
    const rect = el.getBoundingClientRect();
    return { top: rect.top, bottom: rect.bottom, width: rect.width, height: rect.height };
  };
  const hiddenChain = (el) => {
    const chain = [];
    for (let node = el; node; node = node.parentElement) {
      const style = getComputedStyle(node);
      chain.push({ ...sizeOf(node), overflowX: style.overflowX, overflowY: style.overflowY, clipPath: style.clipPath });
    }
    return chain;
  };
  const childTree = (parent) =>
    [...parent.children].map((child) => {
      const display = getComputedStyle(child).display;
      return { display, visible: visible(child), rect: sizeOf(child), children: display === 'contents' ? childTree(child) : [] };
    });
  const pixels = (value) => value.trim().split(/\s+/).filter((token) => /^-?[\d.]+px$/.test(token)).map(parseFloat);
  const rowSnapshot = (row) => {
    const style = getComputedStyle(row);
    const rect = row.getBoundingClientRect();
    const edge = (...names) => names.reduce((sum, name) => sum + (parseFloat(style[name]) || 0), 0);
    const top = edge('borderTopWidth', 'paddingTop');
    return {
      name: describe(row),
      chain: hiddenChain(row),
      children: childTree(row),
      display: style.display,
      contentTop: rect.top + top,
      contentHeight: rect.height - top - edge('borderBottomWidth', 'paddingBottom'),
      tracks: pixels(style.gridTemplateRows),
      rowGap: parseFloat(style.rowGap) || 0,
      alignContent: style.alignContent,
    };
  };
  const rowElements = all.filter((el) => el.matches('tr, [role="row"], [data-row]'));
  const rows = rowElements.map(rowSnapshot);
  const links = all.filter((el) => el.matches('a[href]'));
  const iconButtons = all
    .filter((el) => el.matches('button, [role="button"]') && !(el.textContent || '').trim())
    .map((el) => ({
      name: describe(el),
      accessibleName: nameOf(el),
      hasTooltip: ['title', 'aria-describedby', 'data-tooltip', 'mattooltip'].some((attribute) => el.hasAttribute(attribute)),
    }));
  const fontSizes = new Set();
  const fontWeights = new Set();
  for (const el of all) {
    const hasText = [...el.childNodes].some((node) => node.nodeType === Node.TEXT_NODE && node.textContent.trim());
    if (!hasText) continue;
    const style = getComputedStyle(el);
    fontSizes.add(style.fontSize);
    fontWeights.add(style.fontWeight);
  }
  const headers = all
    .filter((el) => el.matches('th, [role="columnheader"]') && /^(Reviewed|Technology)$/i.test((el.textContent || '').trim()))
    .map((el) => ({
      text: el.textContent.trim(),
      truncated: el.scrollWidth > el.clientWidth + 1,
    }));
  const inner = [...document.body.querySelectorAll('*')].map((el, index) => ({ el, index })).filter(({ el }) => el !== document.body && visible(el) && el.scrollHeight > el.clientHeight && ['auto', 'scroll'].includes(getComputedStyle(el).overflowY)).map(({ el, index }) => ({ index, area: el.clientWidth * el.clientHeight, overflowY: getComputedStyle(el).overflowY, visible: true, ...box(el) }));
  const root = scrollRoots[0];
  const decorationOf = (el) => (el ? getComputedStyle(el).textDecorationLine : '');
  return {
    scrollRootCount: scrollRoots.length,
    explicit: root ? box(root) : null,
    inner,
    document: box(document.scrollingElement),
    tableRows: all
      .filter((el) => el.matches('tr, [role="row"]') && el.closest('table, [role="table"], [role="grid"]'))
      .map((row) => ({
        inHeaderGroup: Boolean(row.closest('thead')),
        cellRoles: [...row.children].map((cell) => cell.getAttribute('role') || (cell.tagName === 'TH' && cell.scope !== 'row' ? 'columnheader' : 'cell')),
      })),
    stickies,
    rawRows: rows,
    links: { rest: links.map((el) => ({ name: describe(el), decoration: decorationOf(el) })), hover: null, focus: null },
    iconButtons,
    detailsCount: document.querySelectorAll('details, summary').length,
    fontSizes: [...fontSizes],
    fontWeights: [...fontWeights],
    headers,
    overlays: [...document.querySelectorAll('.tooltip')].filter(visible).map((el, index) => {
      const rect = el.getBoundingClientRect();
      el.setAttribute('data-audit-overlay', String(index));
      return {
        name: describe(el),
        rect: { left: rect.left, top: rect.top, right: rect.right, bottom: rect.bottom },
        radius: parseFloat(getComputedStyle(el).borderTopLeftRadius) || 0,
        viewport: { width: innerWidth, height: innerHeight },
      };
    }),
    alerts: [...document.querySelectorAll('[role="alert"]')].map((el) => (el.textContent || '').trim().slice(0, 80)),
  };
}

// Runs in the page: tags the first in-viewport navigation link (not a skip link) for the hover and focus probes.
// While a modal dialog is open the page behind it is inert and covered by the backdrop, so the probe looks only
// inside the dialog (no link there means no probe) instead of hovering a link that the overlay intercepts.
function markProbeLink() {
  const scope = document.querySelector('dialog[open]') ?? document;
  const link = [...scope.querySelectorAll('a[href]')].find((el) => {
    const rect = el.getBoundingClientRect();
    const inView = rect.width > 0 && rect.height > 0 && rect.top >= 0 && rect.left >= 0 && rect.bottom <= innerHeight && rect.right <= innerWidth;
    return inView && !el.getAttribute('href').startsWith('#');
  });
  link?.setAttribute('data-audit-probe', '');
  return Boolean(link);
}

// Runs in the page: name, decoration, colours and focus ring of the tagged link now (after a rest, hover or focus read).
function readProbeLink() {
  const el = document.querySelector('[data-audit-probe]');
  const style = getComputedStyle(el);
  return {
    name: el.textContent.trim().slice(0, 30) || el.getAttribute('href'),
    decoration: style.textDecorationLine,
    color: style.color,
    background: style.backgroundColor,
    outlineStyle: style.outlineStyle,
    outlineWidth: style.outlineWidth,
    boxShadow: style.boxShadow,
  };
}

async function settle(page) {
  await page.waitForSelector('app-root *', { timeout: SettleTimeoutMs }).catch(() => undefined);
  await page.evaluate(() => document.fonts.ready);
  await page.waitForTimeout(SettleMs);
}

// Runs in the page: for each tagged overlay, whether the element at every probe point is the overlay (or inside it).
function hitOverlayPoints({ index, points }) {
  const overlay = document.querySelector(`[data-audit-overlay="${index}"]`);
  return points.map(([x, y]) => {
    const hit = document.elementFromPoint(x, y);
    return Boolean(overlay) && Boolean(hit) && overlay.contains(hit);
  });
}

// Probe points come from the pure overlayProbePoints (inside the rounded box), so the probe is not fooled by the corner radius.
async function probeOverlays(page, snapshot) {
  for (const [index, overlay] of snapshot.overlays.entries()) {
    overlay.pointsHit = await page.evaluate(hitOverlayPoints, { index, points: overlayProbePoints(overlay.rect, overlay.radius) });
  }
}

async function probeLinkStates(page, snapshot) {
  if (snapshot.links.rest.length === 0) return;
  const marked = await page.evaluate(markProbeLink);
  if (!marked) return;
  const link = page.locator('[data-audit-probe]');
  // A fixture's click leaves the page in pointer modality, where a programmatic focus() is not :focus-visible.
  // A Tab press puts it in keyboard modality, which is what C5 means by "keyboard focus".
  await page.keyboard.press('Tab');
  await link.focus({ timeout: SettleTimeoutMs });
  snapshot.links.focus = await page.evaluate(readProbeLink);
  await page.evaluate(() => document.activeElement?.blur());
  await page.mouse.move(0, 0);
  await page.waitForTimeout(SettleMs);
  const before = await page.evaluate(readProbeLink);
  await link.hover({ timeout: SettleTimeoutMs });
  await page.waitForTimeout(SettleMs);
  const hovered = await page.evaluate(readProbeLink);
  snapshot.links.hover = { ...hovered, before: { color: before.color, background: before.background } };
}

// Runs in the page: outline and shadow of the first element matching selector that accepts focus (a hidden or disabled
// one is skipped), or null when none does, so a page without such a target is skipped rather than judged.
function readFocusTarget(selector) {
  for (const el of document.querySelectorAll(selector)) {
    el.focus();
    if (document.activeElement !== el) continue;
    const style = getComputedStyle(el);
    const name = el.textContent.trim().slice(0, 30) || el.tagName.toLowerCase();
    return { name, outlineStyle: style.outlineStyle, outlineWidth: style.outlineWidth, boxShadow: style.boxShadow };
  }
  return null;
}

// Keyboard modality (a Tab press first) so a programmatic focus() matches :focus-visible, as in probeLinkStates.
async function probeFocusRings(page, snapshot) {
  await page.keyboard.press('Tab');
  const control = await page.evaluate(readFocusTarget, 'button[tabindex="-1"].link');
  const heading = await page.evaluate(readFocusTarget, ':is(h1, h2, h3)[tabindex="-1"]');
  await page.evaluate(() => document.activeElement?.blur());
  if (control || heading) snapshot.focusRings = { control, heading };
}

async function runAxe(page) {
  await page.addScriptTag({ content: axeSource });
  const result = await withTimeout(
    page.evaluate((tags) => window.axe.run(document, { runOnly: { type: 'tag', values: tags }, resultTypes: ['violations'] }), wcagTags),
    AxeTimeoutMs,
    'axe',
  );
  return result.violations;
}

const outDir = path.join(toolDir, 'out', 'app');
fs.rmSync(outDir, { recursive: true, force: true });
fs.mkdirSync(outDir, { recursive: true });

const pages = [];
const unmatchedApi = new Set();
const browser = await launchBrowser();
try {
  const selected = auditRoutes.filter((route) => args.routes.includes(route.path));
  for (const route of selected) {
    for (const width of route.widths ?? widths) {
      for (const scheme of colorSchemes) {
        const context = await browser.newContext({
          viewport: { width, height: viewportHeights[width] },
          colorScheme: scheme,
          reducedMotion: 'reduce',
        });
        context.setDefaultTimeout(LoadTimeoutMs);
        try {
          await context.route(
            (url) => url.origin === args.baseUrl && url.pathname.startsWith('/api/'),
            (request) => {
              const url = new URL(request.request().url());
              const fixture = fixtureFor(request.request().method(), url.pathname, scenarioFor(route, running));
              if (fixture) return request.fulfill(fixture);
              unmatchedApi.add(`${request.request().method()} ${url.pathname}`);
              return request.fulfill({ status: 404, contentType: 'application/json', body: '{}' });
            },
          );
          const page = await context.newPage();
          await page.goto(`${args.baseUrl}${route.path}`, { waitUntil: 'load', timeout: LoadTimeoutMs });
          await settle(page);
          for (const action of route.actions ?? []) {
            const target = page.getByRole(action.role, { name: action.name, exact: true });
            if (action.hover) await target.hover({ timeout: SettleTimeoutMs });
            else if (action.fill !== undefined) await target.fill(action.fill, { timeout: SettleTimeoutMs });
            else if (action.press !== undefined) await target.press(action.press, { timeout: SettleTimeoutMs });
            else await target.click({ timeout: SettleTimeoutMs });
            await settle(page);
          }
          const snapshot = prepareSnapshot(await page.evaluate(collectSnapshot));
          snapshot.scrollRoot = selectScrollRoot(snapshot).box;
          await probeOverlays(page, snapshot);
          if (width > 320) {
            await probeLinkStates(page, snapshot);
            await probeFocusRings(page, snapshot);
            snapshot.axeViolations = await runAxe(page);
          }
          await page.screenshot({ path: path.join(outDir, `${route.path.replaceAll('/', '_')}${running ? '-running' : ''}-${width}-${scheme}.png`) });
          const results = runChecks(snapshot, width, routeKindFor(route, running));
          pages.push({ route: route.path, width, scheme, results });
        } catch (error) {
          pages.push({
            route: route.path,
            width,
            scheme,
            results: [{ check: 'run', violations: [`could not audit this page: ${String(error.message).split('\n')[0]}`] }],
          });
        } finally {
          await context.close();
        }
      }
    }
  }
} finally {
  await browser.close();
}

const warnings = [...unmatchedApi].map((call) => `no fixture for ${call} (answered 404)`);
process.stdout.write(`${formatReport(pages, warnings)}\nScreenshots: ${outDir}\n`);
process.exit(hasFailures(pages) ? 1 : 0);
