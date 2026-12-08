# 0045. Themed dropdowns are built on Angular Aria and the CDK overlay

- **Status**: Accepted
- **Date**: 2026-12-08

## Context

The app shows native `<select>`s (through `rm-select-field`) in the plan filter bar, the plan
version compare form and the team member skill rows, and a native `<datalist>` for skill names in
the alias group dialog. Native popups ignore our tokens: in dark mode the opened list is the
browser's, and the datalist popup looks different in every browser. The user decided that every
dropdown is a themed custom control and that the skill name field becomes a searchable combobox
where the user can pick a pool skill or keep a new name.

Forces:

- WCAG 2.2 AA and the ARIA 1.2 combobox and listbox patterns: keyboard, screen reader names,
  `aria-activedescendant`, forced colours. Getting these right by hand is error-prone.
- Several dropdowns sit inside native modal `<dialog>`s whose body scrolls. A list placed with
  `position: absolute` is clipped there, and an element outside the dialog is behind the top layer.
- The codebase is a showcase: few dependencies, each justified; no `::ng-deep`.

The package evaluation is in
[docs/dependencies/angular-aria-and-cdk.md](../dependencies/angular-aria-and-cdk.md).

## Decision

- We add `@angular/aria` and its peer `@angular/cdk` to `src/web`, at the same minor as
  `@angular/core`.
- Two shared components own every dropdown: `rm-select-field` (rebuilt: a select-only combobox
  with a listbox popup) and a new `rm-combobox-field` (an editable combobox that filters a list of
  suggestions and keeps free text). They use `ngCombobox`, `ngListbox` and `ngOption` for the
  ARIA roles and keyboard model, and `cdkConnectedOverlay` with `usePopover: 'inline'` so the
  list renders in the top layer next to its field, flips above it when needed and follows scroll.
- Only `src/web/src/app/shared/ui/` imports `@angular/aria` or `@angular/cdk`. Features use the
  `rm-` components. No native `<select>` or `<datalist>` remains in feature templates.
- The opened list has one look, the *Option list* pattern in
  [design-system.md](../ux/design-system.md#option-list-select-and-combobox).

## Alternatives considered

- **Hand-rolled listbox with the Popover API**: no package, but several hundred lines of focus,
  type-ahead and placement code, the parts most likely to be wrong in a demo. The existing
  overflow menu shows the limits: it is clipped inside a scrolling dialog body.
- **Angular Material** (`mat-select`, `mat-autocomplete`): complete, but its theming system
  competes with our tokens and restyling needs `::ng-deep`, which our rules forbid.
- **Keep native `<select>`, style only the closed control**: the opened list stays the browser's
  and cannot be themed (the user rejected this), and the datalist stays inconsistent.

## Consequences

- Positive: tested keyboard and ARIA behaviour from the Angular team; lists are never clipped by
  dialogs; one look for every dropdown in light, dark and forced colours; call sites keep their
  bindings.
- Negative: two packages that must move in lockstep with Angular (`ng update`); behaviour now
  depends on their release notes; jsdom specs may need a small Popover API stub in the test setup.
- Later: the overflow menu could move onto the same overlay to fix its clipping; not in scope.
- Enforcement: review checks that `@angular/aria` and `@angular/cdk` imports appear only under
  `shared/ui/` and that no feature template contains `<select` or `<datalist`; the layout audit
  (ADR 0036) opens dropdowns inside dialogs and checks for clipping and axe violations.
