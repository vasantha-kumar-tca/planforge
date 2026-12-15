import assert from 'node:assert/strict';
import test from 'node:test';
import {
  applicableChecks,
  checkAxe,
  checkBlueprintScrolls,
  checkHeadersNotTruncated,
  checkIconButtons,
  checkLinkDecoration,
  checkNoAlerts,
  checkNoDetails,
  checkNoHorizontalOverflow,
  checkOneScrollRoot,
  checkOverlayVisible,
  checkRowCentres,
  checkStickySurfaces,
  checkTypeScale,
  overlayProbePoints,
  formatReport,
  hasFailures,
  parseAlpha,
  parseArgs,
  runChecks,
} from '../../tools/preview-shots/audit-checks.mjs';
import { auditRoutes, blueprintChoices, fixtureFor, projectId, routeKindFor, runId, scenarioFor, swapLayer } from '../../tools/preview-shots/audit-fixtures.mjs';

const box = (over = {}) => ({ scrollHeight: 100, clientHeight: 100, scrollWidth: 100, clientWidth: 100, ...over });
const clean = () => ({
  scrollRootCount: 1,
  scrollRoot: box(),
  document: box(),
  tableRowCount: 30,
  stickies: [],
  rows: [],
  links: { rest: [], hover: null, focus: null },
  iconButtons: [],
  detailsCount: 0,
  fontSizes: ['14px', '16px'],
  fontWeights: ['400', '600'],
  headers: [],
  alerts: [],
  axeViolations: [],
});

test('parseAlpha reads rgb, rgba, slash and keyword colours', () => {
  const table = [
    ['rgb(1, 2, 3)', 1],
    ['rgba(1, 2, 3, 0.5)', 0.5],
    ['rgb(1 2 3 / 40%)', 0.4],
    ['rgba(0, 0, 0, 0)', 0],
    ['transparent', 0],
    ['oklch(0.5 0.1 200)', 1],
    ['', null],
    ['nonsense', null],
    [undefined, null],
  ];
  for (const [input, expected] of table) assert.equal(parseAlpha(input), expected, String(input));
});

test('C1 needs exactly one scroll root and a non-scrolling document', () => {
  assert.deepEqual(checkOneScrollRoot(clean()), []);
  assert.equal(checkOneScrollRoot({ ...clean(), scrollRootCount: 0 }).length, 1);
  assert.equal(checkOneScrollRoot({ ...clean(), scrollRootCount: 2 }).length, 1);
  assert.equal(checkOneScrollRoot({ ...clean(), document: box({ scrollHeight: 102 }) }).length, 1);
  assert.deepEqual(checkOneScrollRoot({ ...clean(), document: box({ scrollHeight: 101 }) }), [], '1 px tolerance');
});

test('C2 needs 30 rows and a scrolling root', () => {
  const scrolling = { ...clean(), scrollRoot: box({ scrollHeight: 900 }) };
  assert.deepEqual(checkBlueprintScrolls(scrolling), []);
  assert.equal(checkBlueprintScrolls({ ...scrolling, tableRowCount: 29 }).length, 1);
  assert.equal(checkBlueprintScrolls(clean()).length, 1);
  assert.equal(checkBlueprintScrolls({ ...clean(), scrollRoot: null }).length, 1);
});

test('C3 flags translucent sticky surfaces and backdrop filters', () => {
  const solid = { name: 'header', background: 'rgb(255, 255, 255)', backdropFilter: 'none' };
  assert.deepEqual(checkStickySurfaces({ stickies: [solid] }), []);
  assert.equal(checkStickySurfaces({ stickies: [{ ...solid, background: 'rgba(255, 255, 255, 0.9)' }] }).length, 1);
  assert.equal(checkStickySurfaces({ stickies: [{ ...solid, background: 'transparent' }] }).length, 1);
  assert.equal(checkStickySurfaces({ stickies: [{ ...solid, backdropFilter: 'blur(8px)' }] }).length, 1);
  assert.equal(checkStickySurfaces({ stickies: [{ ...solid, background: 'garbage' }] }).length, 1);
});

test('C4 allows 1 px centre spread only', () => {
  const row = (name, centres) => ({
    name,
    cells: centres.map((c) => ({ top: c - 10, bottom: c + 10 })),
    display: 'table-row',
    contentTop: 0,
    contentHeight: 40,
    tracks: [],
    rowGap: 0,
    alignContent: 'normal',
  });
  assert.deepEqual(checkRowCentres({ rows: [row('tr', [10, 10.5, 11])] }), []);
  assert.equal(checkRowCentres({ rows: [row('tr', [10, 12])] }).length, 1);
  assert.deepEqual(checkRowCentres({ rows: [row('tr', [10]), row('tr', [])] }), []);
});

test('C5 forbids underlines everywhere and wants a hover change and a focus ring', () => {
  const before = { color: 'rgb(0, 0, 255)', background: 'rgba(0, 0, 0, 0)' };
  const links = {
    rest: [{ name: 'a', decoration: 'none' }],
    hover: { name: 'a', decoration: 'none', color: 'rgb(0, 0, 200)', background: before.background, before },
    focus: { name: 'a', decoration: 'none', outlineStyle: 'solid', outlineWidth: '2px', boxShadow: 'none' },
  };
  const withLinks = (patch) => checkLinkDecoration({ links: { ...links, ...patch } });
  assert.deepEqual(checkLinkDecoration({ links }), []);
  assert.equal(withLinks({ rest: [{ name: 'a', decoration: 'underline' }] }).length, 1);
  assert.equal(withLinks({ hover: { ...links.hover, decoration: 'underline' } }).length, 1);
  assert.equal(withLinks({ focus: { ...links.focus, decoration: 'underline' } }).length, 1);
  assert.deepEqual(withLinks({ hover: { ...links.hover, color: before.color, background: 'rgb(9, 9, 9)' } }), []);
  assert.equal(withLinks({ hover: { ...links.hover, color: before.color } }).length, 1);
  assert.equal(withLinks({ focus: { ...links.focus, outlineStyle: 'none', outlineWidth: '0px' } }).length, 1);
  assert.deepEqual(withLinks({ focus: { ...links.focus, outlineStyle: 'none', outlineWidth: '0px', boxShadow: '0 0 0 2px blue' } }), []);
  assert.deepEqual(checkLinkDecoration({ links: { rest: [], hover: null, focus: null } }), []);
  assert.equal(checkLinkDecoration({ links: { rest: [{ name: 'nav', decoration: 'underline' }], hover: null, focus: null } }).length, 1);
});

test('C6 wants name and tooltip on icon buttons', () => {
  const ok = { name: 'b', accessibleName: 'Edit', hasTooltip: true };
  assert.deepEqual(checkIconButtons({ iconButtons: [ok] }), []);
  assert.equal(checkIconButtons({ iconButtons: [{ ...ok, accessibleName: '' }] }).length, 1);
  assert.equal(checkIconButtons({ iconButtons: [{ ...ok, hasTooltip: false }] }).length, 1);
  assert.equal(checkIconButtons({ iconButtons: [{ name: 'b', accessibleName: '', hasTooltip: false }] }).length, 2);
});

test('C7 forbids details and summary', () => {
  assert.deepEqual(checkNoDetails({ detailsCount: 0 }), []);
  assert.equal(checkNoDetails({ detailsCount: 2 }).length, 1);
});

test('C8 allows 4 font sizes and weights 400 and 600', () => {
  assert.deepEqual(checkTypeScale({ fontSizes: ['1px', '2px', '3px', '4px', '4px'], fontWeights: ['400', '600'] }), []);
  assert.equal(checkTypeScale({ fontSizes: ['1px', '2px', '3px', '4px', '5px'], fontWeights: ['400'] }).length, 1);
  assert.equal(checkTypeScale({ fontSizes: [], fontWeights: ['400', '500', '700'] }).length, 1);
});

test('C9 flags truncated headers', () => {
  assert.deepEqual(checkHeadersNotTruncated({ headers: [{ text: 'Reviewed', truncated: false }] }), []);
  assert.equal(checkHeadersNotTruncated({ headers: [{ text: 'Technology', truncated: true }] }).length, 1);
});

test('C10 flags horizontal overflow of document and scroll root', () => {
  assert.deepEqual(checkNoHorizontalOverflow(clean()), []);
  assert.equal(checkNoHorizontalOverflow({ ...clean(), document: box({ scrollWidth: 120 }) }).length, 1);
  assert.equal(checkNoHorizontalOverflow({ ...clean(), scrollRoot: box({ scrollWidth: 120 }) }).length, 1);
  assert.deepEqual(checkNoHorizontalOverflow({ ...clean(), scrollRoot: null }), []);
});

test('C11 flags role=alert', () => {
  assert.deepEqual(checkNoAlerts({ alerts: [] }), []);
  assert.equal(checkNoAlerts({ alerts: ['Could not load', ''] }).length, 2);
});

test('axe fails serious and critical axe violations only', () => {
  const node = { target: ['#a', '.b'] };
  const violations = [
    { id: 'color-contrast', impact: 'serious', nodes: [node, node] },
    { id: 'image-alt', impact: 'critical', nodes: [node] },
    { id: 'region', impact: 'moderate', nodes: [node] },
    { id: 'tabindex', impact: 'minor', nodes: [] },
  ];
  const found = checkAxe(violations);
  assert.equal(found.length, 2);
  assert.match(found[0], /color-contrast.*2 node/);
  assert.deepEqual(checkAxe(undefined), []);
  assert.equal(checkAxe([{ id: 'x', impact: 'serious' }]).length, 1);
});

const tooltip = (over = {}) => ({
  name: 'span "Increase duration"',
  rect: { left: 20, top: 40, right: 180, bottom: 70 },
  viewport: { width: 320, height: 700 },
  pointsHit: Array(8).fill(true),
  ...over,
});

test('C12 passes a tooltip inside the viewport that nothing covers, and a page without one', () => {
  assert.deepEqual(checkOverlayVisible({ overlays: [tooltip()] }), []);
  assert.deepEqual(checkOverlayVisible({ overlays: [] }), []);
  assert.deepEqual(checkOverlayVisible({}), []);
});

test('C12 fails a tooltip that sticks out of the viewport on any side', () => {
  const sides = [{ left: -4 }, { top: -1 }, { right: 321 }, { bottom: 701 }];
  for (const side of sides) {
    const found = checkOverlayVisible({ overlays: [tooltip({ rect: { left: 20, top: 40, right: 180, bottom: 70, ...side } })] });
    assert.equal(found.length, 1, JSON.stringify(side));
    assert.match(found[0], /outside the viewport/);
  }
});

test('C12 fails a tooltip that another element covers', () => {
  const found = checkOverlayVisible({ overlays: [tooltip({ pointsHit: [true, false, true, false, true, true, true, true] })] });
  assert.equal(found.length, 1);
  assert.match(found[0], /covered, 2 of 8 probe points/);
  assert.equal(checkOverlayVisible({ overlays: [tooltip(), tooltip({ pointsHit: Array(8).fill(false) })] }).length, 1);
});

test('runChecks runs C12 at 320 px', () => {
  const results = runChecks({ ...clean(), overlays: [tooltip({ pointsHit: [false, true, true, true, true, true, true, true] })] }, 320, 'page');
  assert.equal(results.find((result) => result.check === 'C12').violations.length, 1);
});

test('applicableChecks follows width and route kind', () => {
  assert.deepEqual(applicableChecks(320, 'page'), ['C10', 'C12']);
  assert.ok(applicableChecks(390, 'page').includes('C12') && applicableChecks(2560, 'page').includes('C12'));
  const phone = applicableChecks(390, 'blueprint');
  assert.ok(phone.includes('C10') && !phone.includes('C9') && !phone.includes('C2'));
  const desktop = applicableChecks(1280, 'page');
  assert.ok(desktop.includes('C9') && desktop.includes('axe') && !desktop.includes('C10') && !desktop.includes('C2'));
  assert.ok(applicableChecks(2560, 'blueprint').includes('C2'));
  assert.ok(!applicableChecks(2560, 'page').includes('C2'));
  assert.ok(!applicableChecks(1920, 'blueprint').includes('C2'));
});

test('runChecks reports a clean snapshot and a broken one', () => {
  const results = runChecks(clean(), 1280, 'page');
  assert.ok(results.length > 0 && results.every((result) => result.violations.length === 0));
  const broken = runChecks({ ...clean(), detailsCount: 1 }, 1280, 'page');
  assert.equal(broken.find((result) => result.check === 'C7').violations.length, 1);
});

test('formatReport lists each violation and a summary; hasFailures agrees', () => {
  const pass = [{ route: '/a', width: 390, scheme: 'light', results: [{ check: 'C1', violations: [] }] }];
  assert.match(formatReport(pass), /^PASS: 1 checks on 1 pages$/);
  assert.equal(hasFailures(pass), false);
  const fail = [{ route: '/a', width: 390, scheme: 'dark', results: [{ check: 'C7', violations: ['bad'] }] }];
  const text = formatReport(fail, ['careful']);
  assert.match(text, /FAIL C7 \/a 390 dark: bad/);
  assert.match(text, /warning: careful/);
  assert.match(text, /FAILED: 1 violation/);
  assert.equal(hasFailures(fail), true);
});

test('parseArgs handles defaults, base URL, routes and bad input', () => {
  const known = ['/projects', '/skills'];
  assert.deepEqual(parseArgs([], known), { baseUrl: 'http://localhost:4200', routes: known });
  assert.deepEqual(parseArgs(['http://localhost:4300/x'], known), { baseUrl: 'http://localhost:4300', routes: known });
  assert.deepEqual(parseArgs(['--routes', '/skills'], known).routes, ['/skills']);
  assert.deepEqual(parseArgs(['--routes=/projects, /skills'], known).routes, known);
  assert.deepEqual(parseArgs(['--routes', 'skills,projects'], known).routes, ['/skills', '/projects']);
  const withFragments = [...known, '/projects/1/documents#clarification', '/projects/1/blueprint#swap-suggestions'];
  assert.deepEqual(parseArgs(['--routes', 'swap-suggestions,clarification'], withFragments).routes, [
    '/projects/1/blueprint#swap-suggestions',
    '/projects/1/documents#clarification',
  ]);
  assert.deepEqual(parseArgs(['--routes', 'skills,/skills'], known).routes, ['/skills']);
  assert.throws(() => parseArgs(['--routes', 'nope'], withFragments), /Unknown route/);
  assert.throws(() => parseArgs(['--routes'], known), /comma-separated/);
  assert.throws(() => parseArgs(['--routes', '/nope'], known), /Unknown route/);
  assert.throws(() => parseArgs(['--wat'], known), /Unknown option/);
  assert.throws(() => parseArgs(['not a url'], known), /not a URL/);
  assert.throws(() => parseArgs(['ftp://x'], known), /http or https/);
});

test('fixtures: 30 blueprint rows, known routes answered, unknown routes not', () => {
  assert.equal(blueprintChoices().length, 30);
  const base = `/api/projects/${projectId}`;
  for (const pathname of [
    '/api/projects',
    base,
    `${base}/planning-runs/latest`,
    `${base}/planning-runs/${runId}/blueprint`,
    '/api/resource-pool/members',
    '/api/resource-pool/skills',
  ]) {
    const answer = fixtureFor('GET', pathname);
    assert.equal(answer?.status, 200, pathname);
    assert.doesNotThrow(() => JSON.parse(answer.body), pathname);
  }
  assert.equal(JSON.parse(fixtureFor('GET', `${base}/planning-runs/${runId}/blueprint`).body).choices.length, 30);
  assert.equal(fixtureFor('GET', '/api/unknown'), null);
  assert.equal(fixtureFor('DELETE', '/api/projects'), null);
});

test('audit routes are unique and include exactly one blueprint route', () => {
  const paths = auditRoutes.map((route) => route.path);
  assert.equal(new Set(paths).size, paths.length);
  assert.equal(auditRoutes.filter((route) => route.kind === 'blueprint').length, 1);
});

test('fixtures: settings, plan version and running run are answered', () => {
  const base = `/api/projects/${projectId}`;
  const body = (pathname, scenario) => JSON.parse(fixtureFor('GET', pathname, scenario).body);
  const llm = body('/api/integrations/llm-endpoints');
  assert.ok(llm.endpoints.length >= 1);
  const tools = body('/api/integrations/external-tools');
  assert.ok(tools.servers.some((server) => server.isOn && server.host));
  const blueprint = body(`${base}/planning-runs/${runId}/blueprint`);
  assert.ok(blueprint.externalTools.sources[0].calls > 0 && blueprint.citedPages.length > 0);
  const plan = body(`${base}/plan-versions/latest`);
  assert.ok(plan.risks.externalTools.sources[0].calls > 0 && plan.risks.citedPages[0].sourceDisplayName === 'Microsoft Learn');
  assert.equal(body(`${base}/plan-versions`).versions[0].versionId, plan.versionId);
  const running = scenarioFor(auditRoutes.find((route) => route.path.endsWith('/plan')), true);
  assert.deepEqual(running, { run: 'running', stage: 'ReviewingRisks' });
  assert.equal(body(`${base}/planning-runs/latest`, running).status, 'Running');
  const events = fixtureFor('GET', `${base}/planning-runs/${runId}/events`, running).body;
  assert.match(events, /event: external-call/);
  assert.match(events, /"stage":"ReviewingRisks"/);
});

test('C2 stays on for the blueprint route in Pass A and is dropped in Pass B, when the run panel replaces the table', () => {
  const blueprint = auditRoutes.find((route) => route.kind === 'blueprint');
  assert.equal(routeKindFor(blueprint, false), 'blueprint');
  assert.equal(routeKindFor(blueprint, true), 'page');
  assert.ok(applicableChecks(2560, routeKindFor(blueprint, false)).includes('C2'));
  assert.ok(!applicableChecks(2560, routeKindFor(blueprint, true)).includes('C2'));
  assert.equal(routeKindFor(auditRoutes[0], true), 'page');
});

test('audit routes include /settings and a plan route in the planReady state', () => {
  assert.ok(auditRoutes.some((route) => route.path === '/settings'));
  assert.equal(scenarioFor(auditRoutes.find((route) => route.path.endsWith('/plan')), false).run, 'planReady');
  assert.equal(scenarioFor(auditRoutes[0], false).run, 'review');
});

const routeAt = (suffix) => auditRoutes.find((route) => route.path.endsWith(suffix));
const runUrl = (suffix) => `/api/projects/${projectId}/planning-runs/${suffix}`;

test('clarification fixture: a NeedsClarification run with the model words, audited at 320 px in both passes', () => {
  const route = routeAt('#clarification');
  assert.deepEqual(route.widths, [320]);
  for (const running of [false, true]) {
    const scenario = scenarioFor(route, running);
    assert.equal(scenario.run, 'clarify');
    const run = JSON.parse(fixtureFor('GET', runUrl('latest'), scenario).body);
    assert.equal(run.status, 'NeedsClarification');
    assert.equal(run.stage, 'CheckingScope');
    assert.ok(run.clarification.summary.length > 0 && run.clarification.questions.length >= 2);
  }
  const normal = JSON.parse(fixtureFor('GET', runUrl('latest'), scenarioFor(auditRoutes[0], false)).body);
  assert.equal(normal.clarification, null);
});

test('swap fixture: the dialog is opened by clicks, and the reply has a 0-holder card and no turns left', () => {
  const route = routeAt('#swap-suggestions');
  assert.deepEqual(route.widths, [320]);
  assert.deepEqual(
    route.actions.map((action) => action.name),
    [`Swap ${swapLayer}`, 'Get suggestions'],
  );
  assert.equal(scenarioFor(route, true).run, 'review');
  const blueprint = JSON.parse(fixtureFor('GET', runUrl(`${runId}/blueprint`)).body);
  assert.ok(blueprint.choices.some((choice) => choice.layer === swapLayer));
  const reply = JSON.parse(fixtureFor('POST', runUrl(`${runId}/blueprint/swap-suggestions`)).body);
  assert.ok(reply.suggestions.length >= 1 && reply.suggestions.length <= 3);
  assert.ok(reply.suggestions.some((suggestion) => suggestion.poolHolderCount === 0));
  for (const suggestion of reply.suggestions) {
    assert.deepEqual(Object.keys(suggestion).sort(), ['poolHolderCount', 'reason', 'skillName', 'technology']);
  }
  assert.equal(reply.remainingTurns, 0);
  assert.equal(reply.maxMessageCharacters, 500);
  assert.equal(fixtureFor('GET', runUrl(`${runId}/blueprint/swap-suggestions`)), null);
});

test('discussion fixture: feedback is given by click, fill and click; the reply has a 0-holder gap, a left-out Mandated layer and no turns left', () => {
  const route = routeAt('#blueprint-discussion');
  assert.deepEqual(route.widths, [320]);
  assert.deepEqual(
    route.actions.map((action) => [action.role, action.name, action.fill !== undefined]),
    [
      ['button', 'Give feedback', false],
      ['textbox', 'Your message', true],
      ['button', 'Send', false],
    ],
  );
  assert.ok(route.actions[1].fill.length > 0 && route.actions[1].fill.length <= 500);
  assert.equal(scenarioFor(route, true).run, 'review');
  const choices = JSON.parse(fixtureFor('GET', runUrl(`${runId}/blueprint`)).body).choices;
  const reply = JSON.parse(fixtureFor('POST', runUrl(`${runId}/blueprint/discussion`)).body);
  assert.ok(reply.answer.length > 0);
  assert.equal(reply.proposedChanges.length, 2);
  for (const change of reply.proposedChanges) {
    assert.deepEqual(Object.keys(change).sort(), [
      'currentTechnology', 'layer', 'originIfAccepted', 'poolHolderCount', 'potentialGap', 'reason', 'skillName', 'technology',
    ]);
    const current = choices.find((choice) => choice.layer === change.layer);
    assert.equal(current.technology, change.currentTechnology);
    assert.notEqual(current.origin, 'Mandated');
  }
  assert.ok(reply.proposedChanges.some((change) => change.poolHolderCount === 0 && change.potentialGap));
  assert.equal(reply.mandatedLayersLeftOut.length, 1);
  assert.equal(choices.find((choice) => choice.layer === reply.mandatedLayersLeftOut[0]).origin, 'Mandated');
  assert.equal(reply.remainingTurns, 0);
  assert.equal(reply.maxMessageCharacters, 500);
  assert.equal(fixtureFor('GET', runUrl(`${runId}/blueprint/discussion`)), null);
});

test('C3 skips only the tooltip overlay wrappers and still flags a translucent sticky bar', () => {
  const wrapper = { name: 'div "Increase duration"', background: 'rgba(0, 0, 0, 0)', backdropFilter: 'none', inTooltipOverlay: true };
  assert.deepEqual(checkStickySurfaces({ stickies: [wrapper] }), []);
  assert.equal(checkStickySurfaces({ stickies: [{ ...wrapper, inTooltipOverlay: false }] }).length, 1);
  assert.equal(checkStickySurfaces({ stickies: [{ ...wrapper, inTooltipOverlay: undefined }] }).length, 1);
});

test('C3 flags a translucent sticky element inside a non-tooltip popover', () => {
  const menu = { name: 'div "Actions menu"', background: 'rgba(255, 255, 255, 0.9)', backdropFilter: 'blur(4px)', inTooltipOverlay: false };
  assert.equal(checkStickySurfaces({ stickies: [menu] }).length, 2);
});

test('overlayProbePoints insets corners past the border radius and adds edge midpoints', () => {
  const rect = { left: 20, top: 40, right: 180, bottom: 70 };
  const points = overlayProbePoints(rect, 6);
  assert.equal(points.length, 8);
  assert.deepEqual(points[0], [20 + 2.8, 40 + 2.8]);
  assert.deepEqual(points[2], [180 - 2.8, 70 - 2.8]);
  assert.deepEqual(points.slice(4), [[100, 41], [179, 55], [100, 69], [21, 55]]);
  // every corner point lies inside the rounded corner: its distance to the arc centre is at most the radius
  const [cx, cy] = [rect.left + 6, rect.top + 6];
  assert.ok(Math.hypot(points[0][0] - cx, points[0][1] - cy) <= 6);
  assert.deepEqual(overlayProbePoints(rect)[0], [21, 41]);
});

test('C12 passes when only a rounded corner would miss, and fails when another element covers an edge', () => {
  assert.deepEqual(checkOverlayVisible({ overlays: [tooltip({ pointsHit: Array(8).fill(true) })] }), []);
  const covered = checkOverlayVisible({ overlays: [tooltip({ pointsHit: [true, true, true, true, false, true, true, true] })] });
  assert.equal(covered.length, 1);
  assert.match(covered[0], /1 of 8 probe points/);
});
