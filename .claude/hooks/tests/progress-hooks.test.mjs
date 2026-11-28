// I/O tests: run the hook scripts as child processes against a temp git repository.
import assert from 'node:assert/strict';
import { execFileSync, spawn, spawnSync } from 'node:child_process';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { after, before, test } from 'node:test';
import { fileURLToPath } from 'node:url';

const hooksDir = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
let repo;

const git = (...args) => execFileSync('git', args, { cwd: repo, encoding: 'utf8' });
const write = (file, text) => {
  fs.mkdirSync(path.dirname(path.join(repo, file)), { recursive: true });
  fs.writeFileSync(path.join(repo, file), text);
};
const env = () => {
  const vars = { ...process.env, CLAUDE_PROJECT_DIR: repo };
  delete vars.NODE_TEST_CONTEXT; // the gate may run `node --test` as a child
  return vars;
};
function hook(script, input) {
  const result = spawnSync(process.execPath, [path.join(hooksDir, script)], { input: JSON.stringify(input), encoding: 'utf8', env: env() });
  return { code: result.status, out: result.stdout.trim() ? JSON.parse(result.stdout) : null };
}
function hookAsync(script, input) {
  return new Promise((resolve) => {
    const child = spawn(process.execPath, [path.join(hooksDir, script)], { env: env() });
    child.on('close', resolve);
    child.stdin.end(JSON.stringify(input));
  });
}
const progress = () => JSON.parse(fs.readFileSync(path.join(repo, '.claude', 'progress', 'feat--x.json'), 'utf8'));
const reset = () => fs.rmSync(path.join(repo, '.claude', 'progress'), { recursive: true, force: true });
const pre = (id, agent, description, session = 's1') => ({
  hook_event_name: 'PreToolUse', session_id: session, tool_use_id: id,
  tool_input: { subagent_type: agent, description, prompt: 'see docs/plans/x.md' },
});
const post = (id, text, extra = {}) => ({
  hook_event_name: 'PostToolUse', session_id: 's1', tool_use_id: id,
  tool_input: { subagent_type: 'backend-dev', description: 'Build step 1' },
  tool_response: { content: [{ type: 'text', text }], totalTokens: 9 },
  ...extra,
});
const digest = (source, session, extra = {}) => {
  const { out } = hook('session-digest.mjs', { hook_event_name: 'SessionStart', source, session_id: session, ...extra });
  assert.ok(out?.hookSpecificOutput, `digest hook output: ${JSON.stringify(out)}`);
  return out.hookSpecificOutput.additionalContext;
};

before(() => {
  repo = fs.mkdtempSync(path.join(os.tmpdir(), 'progress-'));
  git('init', '-q', '-b', 'feat/x');
  git('config', 'user.email', 't@t');
  git('config', 'user.name', 't');
  write('a.txt', 'a');
  write('b.txt', 'b');
  write('.gitignore', '.claude/progress/\n.claude/.state/\n');
  git('add', '-A');
  git('commit', '-qm', 'init');
});
after(() => fs.rmSync(repo, { recursive: true, force: true }));

test('gate records started and allows (no output, exit 0)', () => {
  write('b.txt', 'pre-dirty');
  const result = hook('review-gate.mjs', pre('u1', 'backend-dev', 'Build step 1'));
  assert.deepEqual([result.code, result.out], [0, null]);
  const [entry] = progress().entries;
  assert.deepEqual([entry.status, entry.agent, entry.step, entry.viaPrompt], ['started', 'backend-dev', 'build', false]);
  assert.equal(progress().plan, 'docs/plans/x.md');
  assert.ok(entry.startSnapshot['b.txt']);
  assert.ok(fs.existsSync(path.join(repo, '.claude', 'progress', 'feat--x.md')));
});

test('post closes the entry by tool_use_id; files exclude pre-dirty unchanged ones', () => {
  write('a.txt', 'edited');
  write('new.txt', 'new');
  const result = hook('record-agent-run.mjs', post('u1', 'Outcome: DONE - built'));
  assert.equal(result.code, 0);
  assert.match(result.out.hookSpecificOutput.additionalContext, /^phase: /);
  const [entry] = progress().entries;
  assert.deepEqual([entry.status, entry.outcome, entry.tokens], ['completed', 'DONE', 9]);
  assert.deepEqual(entry.files.top.map((file) => file.split(' ')[0]).sort(), ['a.txt', 'new.txt']);
});

test('fallback match without matching id, failure, and no start entry', () => {
  hook('review-gate.mjs', pre('u2', 'backend-dev', 'Build step 1'));
  hook('record-agent-run.mjs', post('other-id', 'Outcome: BLOCKED - x'));
  assert.equal(progress().entries[1].status, 'completed');
  assert.equal(progress().entries.length, 2);

  hook('review-gate.mjs', pre('u3', 'frontend-dev', 'Build step 2'));
  hook('record-agent-run.mjs', {
    hook_event_name: 'PostToolUseFailure', session_id: 's1', tool_use_id: 'u3',
    tool_input: { subagent_type: 'frontend-dev', description: 'Build step 2' }, error: 'usage limit',
  });
  assert.deepEqual([progress().entries[2].status, progress().entries[2].summary], ['failed', 'usage limit']);

  hook('record-agent-run.mjs', post('u9', 'Outcome: DONE - late', { tool_input: { subagent_type: 'docs-sync', description: 'Docs' } }));
  const last = progress().entries.at(-1);
  assert.deepEqual([last.agent, last.status], ['docs-sync', 'completed']);
});

test('background launch is recorded; bad input does not crash', () => {
  const input = { subagent_type: 'ai-agent-engineer', description: 'Long build' };
  hook('review-gate.mjs', pre('u4', input.subagent_type, input.description));
  hook('record-agent-run.mjs', post('u4', '', { tool_response: { status: 'async_launched', agentId: 'ag1' }, tool_input: input }));
  const entry = progress().entries.find((e) => e.toolUseId === 'u4');
  assert.deepEqual([entry.status, entry.agentId], ['background', 'ag1']);
  const bad = spawnSync(process.execPath, [path.join(hooksDir, 'record-agent-run.mjs')], { input: 'not json', encoding: 'utf8', env: env() });
  assert.equal(bad.status, 0);
  assert.match(bad.stdout, /skipped/);
});

test('killed run is INTERRUPTED with exactly the files changed since start; same-session compact is not', () => {
  reset();
  write('pre-dirty.txt', 'was dirty before');
  hook('review-gate.mjs', pre('k1', 'frontend-dev', 'Build step 4', 'sA'));
  write('one.txt', '1');
  write('two.txt', '2');

  assert.doesNotMatch(digest('compact', 'sA'), /INTERRUPTED/);

  const text = digest('resume', 'sB', { context_tokens: 182000, estimated_cache_write_usd: 1.14 });
  assert.ok(text.length <= 2400);
  assert.match(text, /INTERRUPTED: #1 frontend-dev "Build step 4"/);
  assert.match(text, /re-brief frontend-dev/);
  assert.match(text, /one\.txt/);
  assert.match(text, /two\.txt/);
  assert.doesNotMatch(text, /pre-dirty/);
  assert.match(text, /Prefer \/clear/);
  assert.equal(progress().entries[0].status, 'interrupted');

  assert.match(digest('startup', 'sC'), /INTERRUPTED/);

  hook('review-gate.mjs', pre('k2', 'frontend-dev', 'Build step 4 again', 'sC'));
  hook('record-agent-run.mjs', post('k2', 'Outcome: DONE - ok', { session_id: 'sC', tool_input: { subagent_type: 'frontend-dev', description: 'Build step 4 again' } }));
  assert.doesNotMatch(digest('startup', 'sD'), /INTERRUPTED/);
});

test('v2 background entry 10 hours old with no SubagentStop is INTERRUPTED; a v1 one is migrated away once', () => {
  reset();
  const file = path.join(repo, '.claude', 'progress', 'feat--x.json');
  fs.mkdirSync(path.dirname(file), { recursive: true });
  const old = (seq, extra) => ({ ...seeded(seq, 'devex-engineer', 'devex', { status: 'background', outcome: null }), at: new Date(Date.now() - 10 * 3600_000).toISOString(), ...extra });
  fs.writeFileSync(file, JSON.stringify({ schemaVersion: 2, branch: 'feat/x', plan: null, entries: [old(1)] }));
  assert.match(digest('startup', 'sZ'), /INTERRUPTED: #1 devex-engineer/);
  fs.writeFileSync(file, JSON.stringify({ schemaVersion: 1, branch: 'feat/x', plan: null, entries: [old(1)] }));
  assert.doesNotMatch(digest('startup', 'sZ'), /INTERRUPTED/);
  assert.deepEqual([progress().schemaVersion, progress().entries[0].status], [2, 'closed-legacy']);
});

test('digest with no record is one line', () => {
  reset();
  assert.equal(digest('startup', 'z').split('\n').length, 1);
});

test('concurrent starts do not lose entries (lock)', async () => {
  reset();
  await Promise.all(['c1', 'c2', 'c3', 'c4'].map((id) => hookAsync('review-gate.mjs', pre(id, 'backend-dev', `Build ${id}`))));
  assert.deepEqual(progress().entries.map((e) => e.seq).sort(), [1, 2, 3, 4]);
});

// ---- review gate ----

const seeded = (seq, agent, step, extra = {}) => ({
  seq, toolUseId: `s${seq}`, sessionId: 's', agentId: null, status: 'completed', viaPrompt: false, agent, description: 'seed', step,
  reviewKind: null, outcome: 'DONE', summary: '', startSnapshot: {}, files: { changed: 0, top: [] }, checks: {}, ...extra,
});
const seed = (...entries) => {
  const file = path.join(repo, '.claude', 'progress', 'feat--x.json');
  fs.mkdirSync(path.dirname(file), { recursive: true });
  fs.writeFileSync(file, JSON.stringify({ schemaVersion: 1, branch: 'feat/x', plan: 'docs/plans/x.md', entries }));
};
const build = [seeded(1, 'backend-dev', 'build'), seeded(2, 'test-engineer', 'test')];
const agentCall = (id, agent, prompt) => ({
  hook_event_name: 'PreToolUse', session_id: 's9', tool_use_id: id,
  tool_input: { subagent_type: agent, description: prompt.split('\n')[0], prompt, model: 'haiku' },
});
const verdict = (result) => result.out?.hookSpecificOutput;

test('gate: a plain Agent call is allowed and recorded, even when the progress record is corrupt', () => {
  fs.mkdirSync(path.join(repo, '.claude', 'progress'), { recursive: true });
  fs.writeFileSync(path.join(repo, '.claude', 'progress', 'feat--x.json'), '{corrupt');
  for (const input of [pre('p1', 'general-purpose', 'Explore'), pre('p2', 'backend-dev', 'Review: not gated'), { tool_input: { prompt: 'no type' } }, {}]) {
    assert.deepEqual(hook('review-gate.mjs', input), { code: 0, out: null });
  }
});

test('gate: Review: is denied before the feature is complete, and a denied call is not recorded', () => {
  seed();
  const result = hook('review-gate.mjs', agentCall('r1', 'code-reviewer', 'Review: step 2'));
  assert.equal(verdict(result).permissionDecision, 'deny');
  assert.match(verdict(result).permissionDecisionReason, /no completed build step/);
  assert.equal(progress().entries.length, 0);
});

test('gate: Review: on a complete, green feature allows with Opus and records the brief kind', () => {
  seed(...build);
  const result = hook('review-gate.mjs', agentCall('r2', 'code-reviewer', 'Review: step 2'));
  assert.equal(result.code, 0);
  assert.equal(verdict(result).permissionDecision, 'allow');
  assert.equal(verdict(result).updatedInput.model, 'opus');
  assert.equal(verdict(result).updatedInput.prompt, 'Review: step 2');
  const recorded = progress().entries.at(-1);
  assert.deepEqual([recorded.reviewKind, recorded.viaPrompt, recorded.status], ['review', false, 'started']);
});

test('gate: red checks deny the review with the failure summary', () => {
  seed(...build);
  write('.claude/hooks/tests/red.test.mjs', "import { test } from 'node:test';\ntest('red', () => { throw new Error('boom'); });\n");
  try {
    const result = hook('review-gate.mjs', agentCall('r3', 'code-reviewer', 'Review: step 2'));
    assert.equal(verdict(result).permissionDecision, 'deny');
    assert.match(verdict(result).permissionDecisionReason, /Checks are red/);
    assert.match(verdict(result).permissionDecisionReason, /hooks/);
  } finally {
    fs.rmSync(path.join(repo, '.claude', 'hooks'), { recursive: true, force: true });
  }
});

test('gate: a 2nd Review: and the 3rd Re-check ask, and the record notes the permission prompt', () => {
  seed(...build, seeded(3, 'code-reviewer', 'review', { reviewKind: 'review', outcome: 'CHANGES' }));
  const second = hook('review-gate.mjs', agentCall('r4', 'code-reviewer', 'Review: again'));
  assert.equal(verdict(second).permissionDecision, 'ask', verdict(second).permissionDecisionReason);
  assert.equal(progress().entries.at(-1).viaPrompt, true, second.out.systemMessage);

  const recheck = (n) => seeded(10 + n, 'code-reviewer', 'review', { reviewKind: 'recheck', outcome: 'CHANGES' });
  seed(...build, seeded(3, 'code-reviewer', 'review', { reviewKind: 'review', outcome: 'CHANGES' }), recheck(1), recheck(2));
  const third = hook('review-gate.mjs', agentCall('r5', 'code-reviewer', 'Re-check:\nFindings to re-check: 1'));
  assert.equal(verdict(third).permissionDecision, 'ask');
  assert.equal(progress().entries.at(-1).viaPrompt, true);
});

test('gate: Re-check: allows on Sonnet at low effort with the other fields echoed', () => {
  seed(...build, seeded(3, 'code-reviewer', 'review', { reviewKind: 'review', outcome: 'CHANGES' }));
  const prompt = 'Re-check:\nFindings to re-check: 1';
  const result = hook('review-gate.mjs', agentCall('r6', 'code-reviewer', prompt));
  assert.equal(verdict(result).permissionDecision, 'allow');
  assert.deepEqual(verdict(result).updatedInput, {
    subagent_type: 'code-reviewer', description: 'Re-check:', prompt, model: 'sonnet', effort: 'low',
  });
  assert.equal(progress().entries.at(-1).reviewKind, 'recheck');
});

test('gate: bad input denies ("gate error"); a recording error keeps the decision', () => {
  const bad = spawnSync(process.execPath, [path.join(hooksDir, 'review-gate.mjs')], { input: '{not json', encoding: 'utf8', env: env() });
  assert.equal(bad.status, 0);
  assert.equal(JSON.parse(bad.stdout).hookSpecificOutput.permissionDecision, 'deny');
  assert.match(bad.stdout, /gate error/);

  reset();
  fs.mkdirSync(path.join(repo, '.claude'), { recursive: true });
  fs.writeFileSync(path.join(repo, '.claude', 'progress'), 'a file where the folder should be');
  try {
    const result = hook('review-gate.mjs', agentCall('r7', 'general-purpose', 'explore'));
    assert.equal(verdict(result), undefined, 'allowed: no deny in the output');
    assert.match(result.out.systemMessage, /progress recording skipped/);
  } finally {
    fs.rmSync(path.join(repo, '.claude', 'progress'), { force: true });
  }
});

test('guard blocks edits to the progress record', () => {
  const result = spawnSync(process.execPath, [path.join(hooksDir, 'guard-protected-files.mjs')], {
    input: JSON.stringify({ tool_input: { file_path: path.join(repo, '.claude', 'progress', 'feat--x.json') } }),
    encoding: 'utf8',
    env: env(),
  });
  assert.equal(result.status, 2);
});

// ---- denied Agent calls: started entries that PostToolUse never closes ----

import { abandonUnclosedStarts } from '../progress-model.mjs';

test('abandonUnclosedStarts: only this session started entries', () => {
  const entries = [
    { seq: 1, status: 'started', sessionId: 's1', agent: 'a' },
    { seq: 2, status: 'started', sessionId: 's2', agent: 'a' },
    { seq: 3, status: 'background', sessionId: 's1', agent: 'a' },
    { seq: 4, status: 'completed', sessionId: 's1', agent: 'a' },
  ];
  assert.deepEqual(abandonUnclosedStarts(entries, { sessionId: 's1', now: 'T' }).map((entry) => entry.seq), [1]);
  assert.deepEqual(entries.map((entry) => entry.status), ['abandoned', 'started', 'background', 'completed']);
  assert.equal(entries[0].finishedAt, 'T');
  assert.deepEqual(abandonUnclosedStarts(entries, { sessionId: '', now: 'T' }), []);
  assert.deepEqual(abandonUnclosedStarts(undefined, { sessionId: 's1', now: 'T' }), []);
});

test('Stop hook abandons a denied call; the digest does not flag it and the next review is not blocked by it', () => {
  reset();
  hook('review-gate.mjs', pre('d1', 'backend-dev', 'Denied build'));
  hook('review-gate.mjs', pre('d2', 'backend-dev', 'Other session', 's2'));
  assert.equal(progress().entries.length, 2);
  const result = hook('close-abandoned-runs.mjs', { hook_event_name: 'Stop', session_id: 's1', stop_hook_active: false });
  assert.deepEqual([result.code, result.out], [0, null]);
  assert.deepEqual(progress().entries.map((entry) => entry.status), ['abandoned', 'started']);
  assert.ok(!digest('startup', 's9').split('\n').some((line) => line.includes('#1 ') && line.startsWith('INTERRUPTED')));
  reset();
});

test('Stop hook with nothing open does not create a progress record', () => {
  reset();
  assert.deepEqual(hook('close-abandoned-runs.mjs', { hook_event_name: 'Stop', session_id: 's1' }), { code: 0, out: null });
  assert.ok(!fs.existsSync(path.join(repo, '.claude', 'progress')));
});
