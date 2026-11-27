// The pure decisions behind morph.js, kept free of the DOM so they can be unit tested.

/** Set on a <details> once the reader has opened or closed it themselves. */
export const UserToggledAttribute = 'data-user-toggled';

/** Children that carry this attribute are matched by its value instead of by position. */
export const KeyAttribute = 'data-key';

/**
 * A <details> follows the render until the reader toggles it; after that the reader decides.
 * The marker attribute itself is also kept, otherwise the next render would erase it.
 */
export function isUserControlled(element, attribute) {
  if (element.nodeName !== 'DETAILS') return false;
  if (attribute === UserToggledAttribute) return true;
  return attribute === 'open' && element.hasAttribute(UserToggledAttribute);
}

/** The stable identity of a child node, or null when it has none (text, unkeyed elements). */
export function keyOf(node) {
  return node.nodeType === 1 ? node.getAttribute(KeyAttribute) : null;
}
