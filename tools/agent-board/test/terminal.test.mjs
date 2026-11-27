// Tests Claude CLI argument building for new, continued, and specific resumed sessions.
import assert from 'node:assert/strict';
import { describe, it } from 'node:test';
import { buildClaudeArgs } from '../lib/terminal.mjs';

describe('buildClaudeArgs', () => {
  it('starts a fresh session with or without a main agent', () => {
    assert.deepEqual(buildClaudeArgs({}), []);
    assert.deepEqual(buildClaudeArgs({ agent: 'scrum-master' }), ['--agent', 'scrum-master']);
  });

  it('uses --continue when resume is requested without a specific sessionId', () => {
    assert.deepEqual(buildClaudeArgs({ agent: 'scrum-master', resume: true }), ['--agent', 'scrum-master', '--continue']);
    assert.deepEqual(buildClaudeArgs({ resume: true }), ['--continue']);
  });

  it('uses --resume <sessionId> when a valid sessionId is provided', () => {
    const id = '550e8400-e29b-41d4-a716-446655440000';
    assert.deepEqual(buildClaudeArgs({ agent: 'scrum-master', sessionId: id }), ['--agent', 'scrum-master', '--resume', id]);
    assert.deepEqual(buildClaudeArgs({ sessionId: id, resume: true }), ['--resume', id]);
  });

  it('ignores unsafe sessionId values to prevent argument injection', () => {
    assert.deepEqual(buildClaudeArgs({ sessionId: 'abc && calc' }), []);
    assert.deepEqual(buildClaudeArgs({ sessionId: '../etc/passwd', resume: true }), ['--continue']);
  });
});
