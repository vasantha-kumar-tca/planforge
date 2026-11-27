// Tests the pure rules behind the DOM patcher (the DOM part is covered by the README's manual checks).
import assert from 'node:assert/strict';
import { describe, it } from 'node:test';
import { UserToggledAttribute, isUserControlled, keyOf } from '../public/morph-rules.js';

const element = (nodeName, attributes = {}) => ({
  nodeName,
  nodeType: 1,
  hasAttribute: (name) => name in attributes,
  getAttribute: (name) => attributes[name] ?? null,
});

describe('isUserControlled', () => {
  it('lets a render open or close a section the reader has not touched', () => {
    assert.equal(isUserControlled(element('DETAILS'), 'open'), false);
  });

  it('protects open once the reader toggled that section, and keeps the marker itself', () => {
    const toggled = element('DETAILS', { [UserToggledAttribute]: '' });

    assert.equal(isUserControlled(toggled, 'open'), true);
    assert.equal(isUserControlled(toggled, UserToggledAttribute), true);
    assert.equal(isUserControlled(toggled, 'class'), false);
  });

  it('never protects attributes of other elements', () => {
    assert.equal(isUserControlled(element('DIV', { [UserToggledAttribute]: '' }), 'open'), false);
  });
});

describe('keyOf', () => {
  it('reads data-key from elements and ignores text nodes and unkeyed elements', () => {
    assert.equal(keyOf(element('DIV', { 'data-key': 'RM-3' })), 'RM-3');
    assert.equal(keyOf(element('DIV')), null);
    assert.equal(keyOf({ nodeType: 3 }), null);
  });
});
