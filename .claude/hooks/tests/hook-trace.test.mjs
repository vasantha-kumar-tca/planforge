// Hook event trace: pure line building and cap, the fail-open writer, and the three hook scripts against a temp git repo.
import assert from 'node:assert/strict';
import { execFileSync, spawnSync } from 'node:child_process';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { after, before, test } from 'node:test';
import { fileURLToPath } from 'node:url';
import { appendCapped, buildTraceEvent, MaxTraceLines } from '../hook-trace.mjs';
import { traceFile, traceHook } from '../hook-trace-store.mjs';

const hooksDir = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const secret = 'SECRET-PROMPT-REPORT-TEXT';

// ---- pure ----

test('event keeps identifiers and key names only', () => {
  const input = {
    hook_event_name: 'SubagentStop', session_id: 's1', agent_id: 'a1', agent_type: 'devex-engineer', tool_use_id: 't1', cwd: '/r',
    last_assistant_message: secret, tool_input: { prompt: secret }, tool_response: secret,
  };
  const event = buildTraceEvent({ now: 'T', script: 'verify-subagent', input, branch: 'main', result: 'closed seq 3' });
  assert.deepEqual(event, {
    at: 'T', event: 'SubagentStop', script: 'verify-subagent', sessionId: 's1', agentId: 'a1', agentType: 'devex-engineer', toolUseId: 't1',
    inputKeys: Object.keys(input), cwd: '/r', branch: 'main', result: 'closed seq 3',
  });
  assert.ok(!JSON.stringify(event).includes(secret));
});

test('missing, malformed and oversized input is tolerated', () => {
  for (const input of [undefined, null, [], 'text', 7]) {
    const event = buildTraceEvent({ now: 'T', script: 's', input, branch: 'b', result: 'r' });
    assert.equal(event.agentId, null);
    assert.deepEqual(event.inputKeys, []);
  }
  const event = buildTraceEvent({ now: 'T', script: 's', input: { agent_id: 7, cwd: 'x'.repeat(5000) }, branch: null, result: undefined });
  assert.equal(event.agentId, null);
  assert.equal(event.cwd.length, 300);
  assert.equal(event.result, 'unknown');
});

test('appendCapped keeps the last lines and ends with a newline', () => {
  assert.equal(appendCapped('', 'a'), 'a\n');
  assert.equal(appendCapped('a\nb\n', 'c', 2), 'b\nc\n');
  const many = Array.from({ length: MaxTraceLines + 50 }, (_, i) => `l${i}`).join('\n');
  const lines = appendCapped(many, 'last').trim().split('\n');
  assert.equal(lines.length, MaxTraceLines);
  assert.equal(lines.at(-1), 'last');
});

// ---- writer ----

let repo;
before(() => {
  repo = fs.mkdtempSync(path.join(os.tmpdir(), 'hook-trace-'));
  execFileSync('git', ['init', '-q', '-b', 'feat/trace'], { cwd: repo });
  execFileSync('git', ['-c', 'user.name=t', '-c', 'user.email=t@t', 'commit', '-q', '--allow-empty', '-m', 'init'], { cwd: repo });
});
after(() => fs.rmSync(repo, { recursive: true, force: true }));

const lines = () => fs.readFileSync(traceFile(repo), 'utf8').trim().split('\n').map((line) => JSON.parse(line));

test('traceHook appends lines with the resolved branch', () => {
  traceHook(repo, { script: 'x', input: { hook_event_name: 'Stop' }, result: 'one' });
  traceHook(repo, { script: 'x', input: { hook_event_name: 'Stop' }, result: 'two' });
  const events = lines();
  assert.deepEqual(events.map((event) => event.result), ['one', 'two']);
  assert.equal(events.at(-1).branch, 'feat/trace');
  fs.rmSync(traceFile(repo));
});

test('traceHook never throws when the state path is unwritable', () => {
  const blocked = fs.mkdtempSync(path.join(os.tmpdir(), 'hook-trace-blocked-'));
  try {
    fs.mkdirSync(path.join(blocked, '.claude'));
    fs.writeFileSync(path.join(blocked, '.claude', '.state'), 'a file where the directory should be');
    assert.doesNotThrow(() => traceHook(blocked, { script: 'x', input: {}, result: 'r' }));
  } finally {
    fs.rmSync(blocked, { recursive: true, force: true });
  }
});

// ---- scripts ----

const run = (script, input, raw) => {
  const env = { ...process.env, CLAUDE_PROJECT_DIR: repo };
  delete env.NODE_TEST_CONTEXT;
  return spawnSync(process.execPath, [path.join(hooksDir, script)], { input: raw ?? JSON.stringify(input), encoding: 'utf8', env, cwd: repo });
};

test('each progress hook appends one metadata-only line, even for bad input', () => {
  const base = { session_id: 's9', cwd: repo, last_assistant_message: secret, tool_input: { prompt: secret, description: secret, subagent_type: 'backend-dev' } };
  const calls = [
    ['record-agent-run.mjs', { ...base, hook_event_name: 'PostToolUse', tool_use_id: 'tu1', tool_response: secret }],
    ['verify-subagent.mjs', { ...base, hook_event_name: 'SubagentStop', agent_id: 'ag1', agent_type: 'Explore' }],
    ['verify-on-stop.mjs', { ...base, hook_event_name: 'Stop' }],
  ];
  for (const [script, input] of calls) {
    assert.equal(run(script, input).status, 0, script);
  }
  const bad = run('verify-subagent.mjs', null, '{not json');
  assert.equal(bad.status, 0);

  const events = lines();
  assert.deepEqual(events.map((event) => event.script), ['record-agent-run', 'verify-subagent', 'verify-on-stop', 'verify-subagent']);
  assert.deepEqual(events.map((event) => event.event), ['PostToolUse', 'SubagentStop', 'Stop', null]);
  assert.equal(events[0].toolUseId, 'tu1');
  assert.match(events[0].result, /^appended seq \d+$/);
  assert.equal(events[1].agentId, 'ag1');
  assert.match(events[1].result, /^no match on feat\/trace$/);
  assert.match(events[2].result, /^checked/);
  assert.match(events[3].result, /^threw: /);
  assert.ok(events.every((event) => event.branch === 'feat/trace' && event.at));
  assert.ok(!fs.readFileSync(traceFile(repo), 'utf8').includes(secret));
});
