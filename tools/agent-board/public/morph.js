// Patches a live DOM tree to match new HTML, touching only what changed.
// Unchanged elements keep their scroll position, focus, text selection, open <details>
// and running CSS animations, which a plain innerHTML replacement would reset every time.
import { UserToggledAttribute, isUserControlled, keyOf } from './morph-rules.js';

/** Make the children of `container` match `html`. */
export function patchHtml(container, html) {
  const next = document.createElement('template');
  next.innerHTML = html;
  patchChildren(container, next.content);
}

function patchChildren(current, target) {
  const keyed = new Map([...current.children].filter((el) => keyOf(el) !== null).map((el) => [keyOf(el), el]));
  const wanted = [...target.childNodes];
  wanted.forEach((node, index) => {
    const existing = current.childNodes[index] ?? null;
    const key = keyOf(node);
    if (key !== null) placeKeyed(current, node, keyed.get(key), existing);
    else if (!existing) current.appendChild(node);
    else if (keyOf(existing) !== null) current.insertBefore(node, existing); // keep keyed nodes for a later match
    else if (!sameKind(existing, node)) current.replaceChild(node, existing);
    else patchNode(existing, node);
  });
  while (current.childNodes.length > wanted.length) current.lastChild.remove();
}

/** Reuse the element with the same key (moving it into place), or insert the new one. */
function placeKeyed(current, node, match, existing) {
  if (!match) {
    current.insertBefore(node, existing);
    return;
  }
  if (match !== existing) current.insertBefore(match, existing);
  patchNode(match, node);
}

function sameKind(a, b) {
  return a.nodeType === b.nodeType && a.nodeName === b.nodeName;
}

function patchNode(current, target) {
  if (current.nodeType !== Node.ELEMENT_NODE) {
    if (current.nodeValue !== target.nodeValue) current.nodeValue = target.nodeValue;
    return;
  }
  patchAttributes(current, target);
  patchChildren(current, target);
}

function patchAttributes(current, target) {
  for (const { name, value } of target.attributes) {
    if (isUserControlled(current, name)) continue;
    if (current.getAttribute(name) !== value) current.setAttribute(name, value);
  }
  for (const { name } of [...current.attributes]) {
    if (!target.hasAttribute(name) && !isUserControlled(current, name)) current.removeAttribute(name);
  }
  if (current instanceof HTMLInputElement && current.type === 'checkbox') current.checked = target.checked;
}

// A <details> toggle event fires for any change of `open`, including ours and the parser's. A click
// on its summary (mouse, Enter or Space) is the one signal that only a person produces, so it marks
// the section and the following toggle event turns the mark into the data-user-toggled attribute.
const clickedSections = new WeakSet();

document.addEventListener('click', (event) => {
  const summary = event.target instanceof Element ? event.target.closest('summary') : null;
  if (summary?.parentElement instanceof HTMLDetailsElement) clickedSections.add(summary.parentElement);
}, true);

// `toggle` does not bubble, so listen in the capture phase.
document.addEventListener('toggle', (event) => {
  if (!(event.target instanceof HTMLDetailsElement) || !clickedSections.delete(event.target)) return;
  event.target.setAttribute(UserToggledAttribute, '');
}, true);
