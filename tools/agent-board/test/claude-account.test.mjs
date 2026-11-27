// Tests Claude account status normalization (display-only, no secrets).
import assert from 'node:assert/strict';
import { describe, it } from 'node:test';
import { normalizeAccountInfo } from '../lib/claude-account.mjs';

describe('normalizeAccountInfo', () => {
  it('prefers CLI fields and falls back to ~/.claude.json oauthAccount when logged in', () => {
    const info = normalizeAccountInfo(
      { loggedIn: true, authMethod: 'oauth_token', apiProvider: 'firstParty', subscriptionType: 'pro' },
      { oauthAccount: { emailAddress: 'dev@example.com', displayName: 'Dev User', organizationName: 'Acme' } },
    );

    assert.equal(info.loggedIn, true);
    assert.equal(info.email, 'dev@example.com');
    assert.equal(info.displayName, 'Dev User');
    assert.equal(info.orgName, 'Acme');
    assert.equal(info.subscriptionType, 'pro');
    assert.equal(info.authMethod, 'oauth_token');
    assert.equal(info.apiProvider, 'firstParty');
    assert.equal(info.error, null);
  });

  it('does not leak oauthAccount metadata when CLI reports logged out', () => {
    const info = normalizeAccountInfo(
      { loggedIn: false },
      { oauthAccount: { emailAddress: 'stale@example.com', displayName: 'Stale' } },
    );

    assert.equal(info.loggedIn, false);
    assert.equal(info.email, null);
    assert.equal(info.displayName, null);
    assert.equal(info.orgName, null);
  });
});
