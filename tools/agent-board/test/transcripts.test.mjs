// Tests the transcript reader against a throwaway session on disk.
import assert from 'node:assert/strict';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { after, before, describe, it } from 'node:test';
import { SessionTail, listSessions } from '../lib/transcripts.mjs';

const SessionId = 'session-1';
const timestamp = '2026-01-01T10:00:00.000Z';
let directory;

const line = (entry) => `${JSON.stringify({ timestamp, ...entry })}\n`;
const toolUse = (name, input) => line({ type: 'assistant', message: { id: `m-${name}`, content: [{ type: 'tool_use', id: `t-${name}`, name, input }] } });
const peerReport = (origin, text = '') => line({ type: 'user', origin: { kind: 'peer', ...origin }, message: { content: text } });

function pollEvents(...entries) {
  fs.writeFileSync(path.join(directory, `${SessionId}.jsonl`), entries.join(''));
  return new SessionTail(directory, SessionId, 'lead').poll();
}

before(() => {
  directory = fs.mkdtempSync(path.join(os.tmpdir(), 'board-transcripts-'));
});

after(() => {
  fs.rmSync(directory, { recursive: true, force: true });
});

describe('friendly tool labels', () => {
  const labelOf = (name, input) => pollEvents(toolUse(name, input)).find((e) => e.kind === 'tool').label;

  it('describes shell commands by their description, else generically', () => {
    assert.equal(labelOf('Bash', { command: 'cat C:/Users/someone/x', description: 'Show the log' }), 'Show the log');
    assert.equal(labelOf('PowerShell', { command: 'Get-Content C:/Users/someone/x' }), 'Running a command');
  });

  it('shows only the file name, never the absolute path', () => {
    assert.equal(labelOf('Read', { file_path: 'C:\\Users\\someone\\repo\\src\\model.js' }), 'Reading model.js');
    assert.equal(labelOf('Edit', { file_path: '/home/someone/repo/app.js' }), 'Editing app.js');
    assert.equal(labelOf('Write', { file_path: 'C:/Users/someone/notes.md' }), 'Writing notes.md');
  });

  it('describes searches, skills and unknown tools', () => {
    assert.equal(labelOf('Grep', { pattern: 'TODO', path: 'C:/Users/someone/repo' }), 'Searching for TODO');
    assert.equal(labelOf('Glob', { pattern: '**/*.js' }), 'Searching for **/*.js');
    assert.equal(labelOf('Skill', { skill: 'review-checklist' }), 'Using review-checklist');
    assert.equal(labelOf('Mystery', {}), 'Mystery');
  });

  it('strips absolute paths from descriptions and search patterns', () => {
    assert.equal(labelOf('Bash', { description: 'Compile C:\\Users\\someone\\repo\\app.ts now' }), 'Compile app.ts now');
    assert.equal(labelOf('Bash', { description: 'Tail /home/someone/repo/log.txt' }), 'Tail log.txt');
    assert.equal(labelOf('Bash', { description: 'List /Users/someone/repo/src' }), 'List src');
    assert.equal(labelOf('Glob', { pattern: 'C:/Users/someone/repo/**/*.js' }), 'Searching for *.js');
    assert.equal(labelOf('Grep', { pattern: '/home/someone/repo/config.json' }), 'Searching for config.json');
  });

  it('keeps the raw summary for the terminal view', () => {
    const event = pollEvents(toolUse('Bash', { command: 'ls -la', description: 'List files' })).find((e) => e.kind === 'tool');

    assert.equal(event.summary, 'ls -la');
  });
});

describe('hand-back reports', () => {
  it('turns a well-formed peer report into a report event', () => {
    const events = pollEvents(peerReport({ from: 'abc', handbackReportText: ' Done. ' }));

    assert.deepEqual(events.filter((e) => e.kind === 'report').map((e) => [e.fromRun, e.text]), [['agent-abc', 'Done.']]);
  });

  it('survives malformed peer entries without losing the rest of the batch', () => {
    const events = pollEvents(
      peerReport({ from: 42, handbackReportText: 'x' }),
      peerReport({ from: 'abc', handbackReportText: { not: 'text' } }),
      toolUse('Read', { file_path: '/a/b.js' }),
    );

    assert.equal(events.filter((e) => e.kind === 'report').length, 0);
    assert.equal(events.filter((e) => e.kind === 'tool').length, 1);
  });

  it('does not raise a build alarm when a peer report quotes the verification marker', () => {
    const quoted = peerReport({ from: 'abc', handbackReportText: 'ok' }, 'The hook said: Automatic verification failed earlier.');
    const real = line({ type: 'user', message: { content: 'Automatic verification failed: build error' } });

    assert.equal(pollEvents(quoted).filter((e) => e.kind === 'check-failed').length, 0);
    assert.equal(pollEvents(real).filter((e) => e.kind === 'check-failed').length, 1);
  });
});

describe('listSessions', () => {
  it('reads custom titles and first human prompt previews', () => {
    const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'board-sessions-'));
    try {
      fs.writeFileSync(
        path.join(dir, 'sess-with-preview.jsonl'),
        [
          line({ type: 'user', isMeta: true, message: { content: 'meta setup' } }),
          line({ type: 'user', origin: { kind: 'human' }, message: { content: 'Build the sprint board view' } }),
        ].join(''),
      );
      fs.writeFileSync(
        path.join(dir, 'sess-with-title.jsonl'),
        [
          line({ type: 'custom-title', customTitle: 'Sprint 4 Planning' }),
          line({ type: 'user', origin: { kind: 'human' }, message: { content: 'Let us plan sprint 4' } }),
        ].join(''),
      );

      const sessions = listSessions(dir);
      const byId = Object.fromEntries(sessions.map((s) => [s.id, s]));

      assert.equal(byId['sess-with-preview'].title, null);
      assert.equal(byId['sess-with-preview'].preview, 'Build the sprint board view');
      assert.equal(byId['sess-with-title'].title, 'Sprint 4 Planning');
      assert.equal(byId['sess-with-title'].preview, 'Let us plan sprint 4');
    } finally {
      fs.rmSync(dir, { recursive: true, force: true });
    }
  });
});
