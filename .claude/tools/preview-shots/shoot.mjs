// Renders one HTML preview at 390, 1280 and 2560 px, light and dark, at the top and mid-scroll,
// into out/<name>/ (git-ignored). Usage: node .claude/tools/preview-shots/shoot.mjs docs/ux/visual-directions/<name>.html
// Uses the installed Edge, else Chrome, through playwright-core. Never downloads a browser (ADR 0034).
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { midScrollY, resolvePreview, selectScrollRoot, shotPlan } from './plan.mjs';

const toolDir = path.dirname(fileURLToPath(import.meta.url));
const repoRoot = path.resolve(toolDir, '..', '..', '..');
const LaunchTimeoutMs = 30_000;
const LoadTimeoutMs = 15_000;
const LayoutTimeoutMs = 5_000;
const channels = ['msedge', 'chrome'];

function fail(message) {
  process.stderr.write(`${message}\n`);
  process.exit(1);
}

let chromium;
try {
  ({ chromium } = await import('playwright-core'));
} catch {
  fail('playwright-core is not installed. Run: npm ci --prefix .claude/tools/preview-shots');
}

let previewPath;
try {
  previewPath = resolvePreview(process.argv[2], repoRoot);
} catch (error) {
  fail(error.message);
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

const outDir = path.join(toolDir, 'out', path.basename(previewPath, '.html'));
fs.rmSync(outDir, { recursive: true, force: true });
fs.mkdirSync(outDir, { recursive: true });

// Runs in the page: describes the scroll candidates; selectScrollRoot (plan.mjs) chooses.
function collectScrollSnapshot() {
  const box = (el) => ({ scrollHeight: el.scrollHeight, clientHeight: el.clientHeight });
  const explicit = document.querySelector('[data-scroll-root]');
  const candidates = [...document.body.querySelectorAll('*')];
  window.__scrollCandidates = candidates;
  window.__explicitRoot = explicit;
  const inner = candidates.map((el, index) => {
    const style = getComputedStyle(el);
    const rect = el.getBoundingClientRect();
    const visible = style.display !== 'none' && style.visibility !== 'hidden' && rect.width > 0 && rect.height > 0;
    return { index, area: rect.width * rect.height, overflowY: style.overflowY, visible, ...box(el) };
  });
  return { explicit: explicit ? box(explicit) : null, document: box(document.scrollingElement), inner };
}

// Runs in the page: scrolls the chosen root to y.
function scrollRootTo({ kind, index, y }) {
  const target =
    kind === 'explicit' ? window.__explicitRoot : kind === 'inner' ? window.__scrollCandidates[index] : document.scrollingElement;
  target.scrollTop = y;
}

async function saveShot(page, shot) {
  const file = path.join(outDir, shot.fileName);
  await page.screenshot({ path: file });
  process.stdout.write(`${file}\n`);
}

const previewUrl = pathToFileURL(previewPath).href;
const blockedUrls = new Set();
const browser = await launchBrowser();
try {
  const plan = shotPlan();
  for (const top of plan.filter((shot) => shot.position === 'top')) {
    const { width, height, colorScheme } = top;
    const mid = plan.find((shot) => shot.width === width && shot.colorScheme === colorScheme && shot.position === 'mid');
    const context = await browser.newContext({ viewport: { width, height }, colorScheme, reducedMotion: 'reduce' });
    try {
      await context.route('**/*', (route) => {
        const url = route.request().url();
        if (url.startsWith('file:')) return route.continue();
        blockedUrls.add(url);
        return route.abort();
      });
      const page = await context.newPage();
      await page.goto(previewUrl, { waitUntil: 'load', timeout: LoadTimeoutMs });
      await page.evaluate(() => document.fonts.ready);
      await saveShot(page, top);
      const root = selectScrollRoot(await page.evaluate(collectScrollSnapshot));
      const scrollY = midScrollY(root.box.scrollHeight, root.box.clientHeight);
      const label = `${width} ${colorScheme}: scroll root ${root.kind}`;
      if (root.kind === 'none' || scrollY === 0) {
        process.stdout.write(`${label}: too little overflow to scroll (page fits the viewport); mid shot taken at top
`);
      } else {
        process.stdout.write(`${label}
`);
        await page.evaluate(scrollRootTo, { kind: root.kind, index: root.index, y: scrollY });
        await page.waitForFunction(
          () => new Promise((resolve) => requestAnimationFrame(() => requestAnimationFrame(() => resolve(true)))),
          null,
          { timeout: LayoutTimeoutMs },
        );
      }
      await saveShot(page, mid);
    } finally {
      await context.close();
    }
  }
  for (const url of blockedUrls) process.stdout.write(`warning: blocked non-file request: ${url}\n`);
} finally {
  await browser.close();
}
