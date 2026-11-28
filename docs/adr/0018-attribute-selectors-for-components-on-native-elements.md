# 0018. Attribute selectors for components that enhance a native element

- **Status**: Accepted (2026-11-27)
- **Date**: 2026-11-27

## Context

The lint rule `@angular-eslint/component-selector` in
[`src/web/eslint.config.js`](../../src/web/eslint.config.js) allowed only element selectors
(`rm-*`, kebab-case). The design system specifies the button as a component placed on a native
`<button>`: `button[rmButton]` ([design system, Button](../ux/design-system.md#button)). It needs
a template (a decorative spinner and the busy label) and must keep what a native button gives for
free: its role, focus, Enter and Space activation, and form submission. See
[`button.ts`](../../src/web/src/app/shared/ui/button/button.ts).

A wrapper element (`<rm-button>`) would put a custom element around the `<button>` and force us to
forward `type`, `aria-*`, `form` and click events by hand. A directive keeps the native element
but cannot have a template.

## Decision

We allow attribute selectors for components, only for components that enhance a native element.
The rule is:

```js
'@angular-eslint/component-selector': ['error', [
  { type: 'element', prefix: 'rm', style: 'kebab-case' },
  { type: 'attribute', prefix: 'rm', style: 'camelCase' },
]],
```

Each selector type keeps its own style: element selectors stay kebab-case (`rm-skill-chip`),
attribute selectors are camelCase (`rmButton`). An attribute component's selector names the
native element it enhances (`button[rmButton]`, never a bare `[rmButton]`). Every other component
stays an element selector.

## Alternatives considered

- **Make `rmButton` a directive and restore the old rule**: a directive has no template, so the
  spinner and busy label would have to be created with DOM calls in TypeScript or repeated in
  every caller's template. Busy-state markup would drift between screens and is harder to test
  and to read. Rejected.
- **A wrapper component `<rm-button>`**: keeps the old rule, but the real `<button>` sits inside
  a custom element. Callers lose direct access to native attributes and form submission unless
  each is forwarded, which is extra code and a source of accessibility bugs. Rejected.
- **One combined option** (`type: ['element', 'attribute']`, `style: ['kebab-case',
  'camelCase']`): would also accept kebab-case attributes and camelCase elements. Rejected for
  the per-type form above, which is stricter.

## Consequences

- Positive: the button keeps native semantics and keyboard behaviour while owning its busy-state
  markup in one place. Selectors still carry the `rm` prefix and one style per type.
- Negative: two selector shapes exist for components, so a newcomer must know when each applies.
- Enforcement: the lint rule checks prefix and style per type. Lint cannot check "only on a native
  element" or "the selector names the element": `code-reviewer` checks that in review, and the
  rule's comment in `eslint.config.js` points to this ADR.
