// SubagentStop hook: pure decisions (subagent-gate.mjs) and the script against a temp git repository.
import assert from 'node:assert/strict';
import { execFileSync, spawnSync } from 'node:child_process';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { after, before, test } from 'node:test';
import { fileURLToPath } from 'node:url';
import { createCheckSets } from '../checks.mjs';
import { decideSubagentStop, reportProblem, findBackgroundRun, reviewKindOfRun, sidesToCheck } from '../subagent-gate.mjs';

const hooksDir = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const good = 'Outcome: DONE - built it\nFiles: a.txt\nChecks: green\nOpen issues: none';

// ---- pure ----

const staleOf = (...names) => createCheckSets('/r').filter((set) => names.includes(set.name)).map((checkSet) => ({ checkSet, fingerprint: 'f' }));
const names = (stale) => stale.map(({ checkSet }) => checkSet.name);

test('agents map to their own side', () => {
  const stale = staleOf('backend', 'frontend', 'hooks');
  const sides = (agent) => names(sidesToCheck(agent, stale));
  assert.deepEqual(sides('backend-dev'), ['backend']);
  assert.deepEqual(sides('ai-agent-engineer'), ['backend']);
  assert.deepEqual(sides('frontend-dev'), ['frontend']);
  assert.deepEqual(sides('devex-engineer'), ['hooks']);
  assert.deepEqual(sides('test-engineer'), ['backend', 'frontend', 'hooks']);
  for (const readOnly of ['code-reviewer', 'solution-architect', 'ux-designer', 'docs-sync', 'unknown']) {
    assert.deepEqual(sides(readOnly), []);
  }
});

test('report format: verdict-first line and word cap', () => {
  assert.equal(reportProblem(good, 'backend-dev'), null);
  assert.equal(reportProblem('\n\nOutcome: CHANGES - two issues', 'code-reviewer'), null);
  assert.match(reportProblem('Sure! Here is my report.\nOutcome: DONE - x', 'backend-dev'), /first line/);
  assert.match(reportProblem('', 'backend-dev'), /first line/);
  assert.match(reportProblem('Outcome: DONE -', 'backend-dev'), /first line/);
  const words = (n) => `Outcome: DONE - x\n${'w '.repeat(n - 4)}`;
  assert.equal(reportProblem(words(250), 'backend-dev'), null);
  assert.match(reportProblem(words(251), 'backend-dev'), /251 words; the cap is 250/);
  assert.equal(reportProblem(words(400), 'code-reviewer'), null);
  assert.match(reportProblem(words(401), 'code-reviewer'), /cap is 400/);
});

test('word cap follows the brief kind; unknown kind falls back to the agent type', () => {
  const words = (n) => `Outcome: DONE - x\n${'w '.repeat(n - 4)}`;
  assert.equal(reportProblem(words(400), 'code-reviewer', 'review'), null);
  assert.match(reportProblem(words(401), 'code-reviewer', 'review'), /cap is 400/);
  assert.match(reportProblem(words(251), 'code-reviewer', 'recheck'), /cap is 250/);
  assert.match(reportProblem(words(251), 'code-reviewer', null), /cap is 250/);
  assert.equal(reportProblem(words(300), 'ux-designer', 'review'), null);
  assert.equal(reportProblem(words(400), 'code-reviewer', undefined), null);
  assert.match(reportProblem(words(251), 'backend-dev', undefined), /cap is 250/);
});

test('reviewKindOfRun finds the started entry of the agent, or the background one by id', () => {
  const entries = [
    { agent: 'code-reviewer', status: 'completed', reviewKind: 'review' },
    { agent: 'code-reviewer', status: 'started', reviewKind: 'recheck' },
    { agent: 'backend-dev', status: 'started', reviewKind: null },
    { agent: 'code-reviewer', status: 'background', agentId: 'a1', reviewKind: 'review' },
  ];
  assert.equal(reviewKindOfRun(entries, { agentType: 'code-reviewer', agentId: 'zz' }), 'recheck');
  assert.equal(reviewKindOfRun(entries, { agentType: 'code-reviewer', agentId: 'a1' }), 'review');
  assert.equal(reviewKindOfRun(entries, { agentType: 'backend-dev' }), null);
  assert.equal(reviewKindOfRun(entries, { agentType: 'docs-sync' }), undefined);
  assert.equal(reviewKindOfRun(undefined, { agentType: 'docs-sync' }), undefined);
});

test('decision: red checks block, loop guard stops after 3, format blocks once', () => {
  const base = { agentType: 'backend-dev', failures: [], blocks: 0, stopHookActive: false, report: good };
  assert.deepEqual(decideSubagentStop(base), { output: null, blocks: 0, done: true });

  const red = decideSubagentStop({ ...base, failures: ['backend check failed'] });
  assert.deepEqual([red.output.decision, red.blocks, red.done], ['block', 1, false]);
  const third = decideSubagentStop({ ...base, failures: ['x'], blocks: 2, stopHookActive: true });
  assert.deepEqual([third.output.decision, third.blocks], ['block', 3]);
  const fourth = decideSubagentStop({ ...base, failures: ['x'], blocks: 3, stopHookActive: true });
  assert.deepEqual([fourth.output.decision, fourth.done, fourth.blocks], [undefined, true, 0]);
  assert.match(fourth.output.systemMessage, /still failing/);

  const bad = decideSubagentStop({ ...base, report: 'Here you go' });
  assert.deepEqual([bad.output.decision, bad.done], ['block', false]);
  assert.match(bad.output.reason, /first line/);
  assert.deepEqual(decideSubagentStop({ ...base, report: 'Here you go', stopHookActive: true }), { output: null, blocks: 0, done: true });
});

// ---- script ----

let repo;
const git = (...args) => execFileSync('git', args, { cwd: repo, encoding: 'utf8' });
const write = (file, text) => {
  fs.mkdirSync(path.dirname(path.join(repo, file)), { recursive: true });
  fs.writeFileSync(path.join(repo, file), text);
};
function hook(input) {
  const env = { ...process.env, CLAUDE_PROJECT_DIR: repo };
  delete env.NODE_TEST_CONTEXT;
  const result = spawnSync(process.execPath, [path.join(hooksDir, 'verify-subagent.mjs')], { input: JSON.stringify(input), encoding: 'utf8', env, cwd: repo });
  return { code: result.status, out: result.stdout.trim() ? JSON.parse(result.stdout) : null };
}
const stop = (agentType, extra = {}) => ({
  hook_event_name: 'SubagentStop', agent_type: agentType, agent_id: 'a1', last_assistant_message: good, ...extra,
});
const progressFile = () => path.join(repo, '.claude', 'progress', 'feat--x.json');

before(() => {
  repo = fs.mkdtempSync(path.join(os.tmpdir(), 'subagent-'));
  git('init', '-q', '-b', 'feat/x');
  git('config', 'user.email', 't@t');
  git('config', 'user.name', 't');
  write('a.txt', 'a');
  write('.gitignore', '.claude/progress/\n.claude/.state/\n');
  for (const agent of ['backend-dev', 'code-reviewer', 'devex-engineer', 'docs-sync']) {
    write(`.claude/agents/${agent}.md`, `---\nname: ${agent}\n---\n`);
  }
  git('add', '-A');
  git('commit', '-qm', 'init');
});
after(() => fs.rmSync(repo, { recursive: true, force: true }));

test('devex-engineer with a green hooks side may stop; read-only agent skips checks', () => {
  write('.claude/hooks/tests/ok.test.mjs', "import { test } from 'node:test';\ntest('ok', () => {});\n");
  assert.deepEqual(hook(stop('devex-engineer')), { code: 0, out: null });
  write('.claude/hooks/tests/ok.test.mjs', "import { test } from 'node:test';\ntest('bad', () => { throw new Error('boom'); });\n");
  assert.equal(hook(stop('code-reviewer')).out, null);
});

test('red own side blocks, loop guard releases after 3 blocks', () => {
  const first = hook(stop('devex-engineer'));
  assert.equal(first.out.decision, 'block');
  assert.match(first.out.reason, /hook tests/);
  assert.equal(hook(stop('devex-engineer', { stop_hook_active: true })).out.decision, 'block');
  assert.equal(hook(stop('devex-engineer', { stop_hook_active: true })).out.decision, 'block');
  const released = hook(stop('devex-engineer', { stop_hook_active: true }));
  assert.equal(released.out.decision, undefined);
  assert.match(released.out.systemMessage, /still failing/);
});

test('bad report format blocks once, then lets the agent stop', () => {
  write('.claude/hooks/tests/ok.test.mjs', "import { test } from 'node:test';\ntest('ok', () => {});\n");
  const bad = stop('docs-sync', { last_assistant_message: 'Happy to help! Done.' });
  assert.equal(hook(bad).out.decision, 'block');
  assert.equal(hook({ ...bad, stop_hook_active: true }).out, null);
});

test('closes the matching background entry under the lock', () => {
  const entry = (seq, agent, agentId) => ({
    seq, toolUseId: `u${seq}`, sessionId: 's', agentId, status: 'background', agent, description: 'd', startSnapshot: {},
    files: { changed: 0, top: [] }, checks: {}, outcome: null, summary: '',
  });
  fs.mkdirSync(path.dirname(progressFile()), { recursive: true });
  fs.writeFileSync(progressFile(), JSON.stringify({ schemaVersion: 2, branch: 'feat/x', entries: [entry(1, 'backend-dev', 'a1'), entry(2, 'backend-dev', 'other')] }));
  assert.equal(hook(stop('backend-dev')).out, null);
  const [closed, untouched] = JSON.parse(fs.readFileSync(progressFile(), 'utf8')).entries;
  assert.deepEqual([closed.status, closed.outcome, closed.finishedAt !== null], ['completed', 'DONE', true]);
  assert.equal(untouched.status, 'background');
  assert.ok(!fs.existsSync(`${progressFile()}.lock`));
});

test('the recorded brief kind sets the cap: a Re-check: report is held to 250 words, a Review: report to 400', () => {
  const started = (reviewKind) => ({
    seq: 1, toolUseId: 'u', sessionId: 's', agentId: null, status: 'started', agent: 'code-reviewer', description: 'd', reviewKind,
    startSnapshot: {}, files: { changed: 0, top: [] }, checks: {}, outcome: null, summary: '',
  });
  const long = `Outcome: CHANGES - findings\n${'w '.repeat(300)}`;
  const seed = (reviewKind) => {
    fs.mkdirSync(path.dirname(progressFile()), { recursive: true });
    fs.writeFileSync(progressFile(), JSON.stringify({ branch: 'feat/x', entries: [started(reviewKind)] }));
  };
  seed('recheck');
  assert.match(hook(stop('code-reviewer', { last_assistant_message: long })).out.reason, /cap is 250/);
  seed('review');
  assert.equal(hook(stop('code-reviewer', { last_assistant_message: long })).out, null);
  fs.rmSync(progressFile());
  assert.equal(hook(stop('code-reviewer', { last_assistant_message: long })).out, null, 'no entry: agent type fallback gives 400');
});

test('format block applies to team agents only, not built-ins (S2)', () => {
  const base = { agentType: 'Explore', failures: [], blocks: 0, stopHookActive: false, report: 'Here you go' };
  assert.deepEqual(decideSubagentStop({ ...base, teamAgent: false }), { output: null, blocks: 0, done: true });
  assert.equal(decideSubagentStop({ ...base, teamAgent: true }).output.decision, 'block');
  assert.equal(hook(stop('Explore', { last_assistant_message: 'Here you go' })).out, null, 'script: built-in agent');
  assert.equal(hook(stop('docs-sync', { last_assistant_message: 'Here you go' })).out.decision, 'block', 'script: team agent');
});

test('a green own-side run clears the red lastRun left by an earlier run (N7)', () => {
  const stateFile = path.join(repo, '.claude', '.state', 'verify-state.json');
  const hooksTest = (name, body) => `import { test } from 'node:test';\ntest('${name}', () => { ${body} });\n`;
  write('.claude/hooks/tests/n7.test.mjs', hooksTest('bad', "throw new Error('boom');"));
  assert.equal(hook(stop('devex-engineer')).out.decision, 'block');
  assert.equal(JSON.parse(fs.readFileSync(stateFile, 'utf8')).lastRun.sides.hooks, 'red');
  write('.claude/hooks/tests/n7.test.mjs', hooksTest('ok', ''));
  assert.equal(hook(stop('devex-engineer')).out, null);
  assert.equal(JSON.parse(fs.readFileSync(stateFile, 'utf8')).lastRun.sides.hooks, 'green');
});

test('bad input fails open', () => {
  const result = spawnSync(process.execPath, [path.join(hooksDir, 'verify-subagent.mjs')], {
    input: '{not json', encoding: 'utf8', env: { ...process.env, CLAUDE_PROJECT_DIR: repo },
  });
  assert.equal(result.status, 0);
  assert.match(result.stdout, /verify-subagent skipped/);
});

test('findBackgroundRun: by id, else oldest open of the type in the session, ignoring closed entries', () => {
  const at = '2026-01-01T10:00:00.000Z';
  const e = (seq, agent, agentId, extra = {}) => ({ seq, agent, agentId, sessionId: 's', status: 'background', at, ...extra });
  const entries = [e(1, 'devex-engineer', null), e(2, 'devex-engineer', 'x'), e(3, 'backend-dev', null)];
  assert.equal(findBackgroundRun(entries, { agentType: 'devex-engineer', agentId: 'x', sessionId: 's' }).seq, 2);
  assert.equal(findBackgroundRun(entries, { agentType: 'devex-engineer', agentId: 'other', sessionId: 's' }).seq, 1);
  assert.equal(findBackgroundRun(entries, { agentType: 'devex-engineer', agentId: 'x', sessionId: 'elsewhere' }).seq, 2);
  assert.equal(findBackgroundRun(entries, { agentType: 'devex-engineer', sessionId: 'elsewhere' }), undefined);
  assert.equal(findBackgroundRun([e(4, 'devex-engineer', 'q', { status: 'closed-legacy' })], { agentType: 'devex-engineer', agentId: 'q', sessionId: 's' }), undefined);
});

test('findBackgroundRun: a sync run of the type stopping does not close its background sibling (S1)', () => {
  const background = { seq: 1, agent: 'docs-sync', agentId: 'bg', sessionId: 's', status: 'background' };
  const sync = { seq: 2, agent: 'docs-sync', agentId: null, sessionId: 's', status: 'started' };
  assert.equal(findBackgroundRun([background, sync], { agentType: 'docs-sync', agentId: 'sync-id', sessionId: 's' }), undefined);
  assert.equal(findBackgroundRun([background, sync], { agentType: 'docs-sync', agentId: 'bg', sessionId: 's' }).seq, 1, 'its own id still matches');
  assert.equal(findBackgroundRun([background], { agentType: 'docs-sync', agentId: 'sync-id', sessionId: 's' }).seq, 1, 'no sync run: fallback applies');
  assert.equal(findBackgroundRun([background, { ...sync, agent: 'backend-dev' }], { agentType: 'docs-sync', agentId: 'x', sessionId: 's' }).seq, 1, 'other types do not count');
});

test('async launch without a matching id is still closed at SubagentStop (real-shaped inputs)', () => {
  const run = (script, input) => spawnSync(process.execPath, [path.join(hooksDir, script)], {
    input: JSON.stringify(input), encoding: 'utf8', env: { ...process.env, CLAUDE_PROJECT_DIR: repo, NODE_TEST_CONTEXT: '' }, cwd: repo,
  });
  fs.rmSync(path.dirname(progressFile()), { recursive: true, force: true });
  const toolInput = { subagent_type: 'docs-sync', description: 'Docs pass', prompt: 'x', run_in_background: true };
  const base = { session_id: 'sess', tool_use_id: 'toolu_1', tool_input: toolInput };
  run('review-gate.mjs', { ...base, hook_event_name: 'PreToolUse', tool_name: 'Agent' });
  const launch = { isAsync: true, status: 'async_launched', description: 'Docs pass', prompt: 'x', outputFile: 'out.txt' }; // no agentId
  run('record-agent-run.mjs', { ...base, hook_event_name: 'PostToolUse', tool_name: 'Agent', tool_response: launch });
  assert.equal(JSON.parse(fs.readFileSync(progressFile(), 'utf8')).entries[0].status, 'background');
  run('verify-subagent.mjs', { hook_event_name: 'SubagentStop', session_id: 'sess', agent_type: 'docs-sync', agent_id: 'real-id', last_assistant_message: good });
  const [entry] = JSON.parse(fs.readFileSync(progressFile(), 'utf8')).entries;
  assert.deepEqual([entry.status, entry.outcome], ['completed', 'DONE']);
});
