---
name: build-ui-component
description: Frontend-dev recipe for a ReqMapper presentational Angular component - signal inputs and outputs only, OnPush, accessible semantic markup, design tokens, no services or HTTP, empty/loading/error display states, and a DOM-level Vitest spec. Use for tables, cards, utilisation bars, gap alerts, chips and forms.
context: fork
agent: frontend-dev
---

# Build a UI component

## Task

$ARGUMENTS

(If no task is given above, apply this skill to the task in your brief.)

Generate: `npx ng generate component <features/x/components/name | shared/ui/name>` from
`src/web` (applies OnPush and SCSS).

## Contract

```ts
export class UtilisationBar {
  readonly member = input.required<MemberUtilisation>();
  readonly overloadThreshold = input(100);
  readonly selected = output<string>();             // emits member ID
  protected readonly percent = computed(() => ...); // derived display values only
}
```

- Inputs/outputs only; no `inject()` of services, stores or `HttpClient`.
- Derived values with `computed()`; no methods called from the template to compute data.
- Feature-specific components live in `features/<feature>/components/`; reusable ones in
  `shared/ui/` (and must not import feature code).

## Markup and style

- Semantic elements (`<table>`, `<button>`, `<ul>`, `<progress>`/`role="progressbar"` with
  `aria-valuenow`), labels for every form control, keyboard reachable, visible focus.
- Colour is never the only signal (a gap alert also has an icon/text).
- Styles use CSS custom properties from `src/styles.scss` (add a token there if needed). No
  hard-coded colours, `::ng-deep` or `!important`.
- Show explicit empty, loading and error states when the component displays data.

## Spec (next to the component)

Render through `TestBed` with `fixture.componentRef.setInput(...)`; assert visible text, ARIA
attributes and states; simulate clicks/keys and assert emitted outputs. No snapshot tests.

## Verify

`npm run lint`, `npm run test:ci`, `npm run build` from `src/web`.
