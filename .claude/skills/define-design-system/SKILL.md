---
name: define-design-system
description: UX-designer skill that maintains docs/ux/design-system.md - the token spec (colour with contrast ratios, spacing, typography, elevation, motion) named after the CSS custom properties in src/web/src/styles.scss, and the shared UI patterns (tables, forms, chips, utilisation bars, gap alerts, streaming progress). It specifies; frontend-dev implements. Use when a feature needs a new token or pattern, or for the first UI feature.
context: fork
agent: ux-designer
---

# Define the design system

## Task

$ARGUMENTS

(If no task is given above, apply this skill to the task in your brief.)

## Steps

1. Read `docs/ux/design-system.md` (create it from the outline below if missing),
   `src/web/src/styles.scss` and `src/web/src/app/shared/`.
2. Add or change only what the current feature needs. Keep one name per concept.
3. Record which tokens and patterns are new or changed, so frontend-dev can implement them in
   `src/styles.scss` and `shared/`. You never edit those files.

## Outline of `docs/ux/design-system.md`

```
# Design system

## Tokens
### Colour
| Token | Value | Use | Contrast (against) |
|---|---|---|---|
| --color-text | #... | body text | 12.6:1 (--color-surface) |

### Spacing      --space-1 ... (one scale, e.g. 4 px steps)
### Typography   --font-family, --font-size-*, --line-height-*, --font-weight-*
### Elevation    --shadow-*, --radius-*
### Motion       --motion-duration-*, --motion-easing-*; honour prefers-reduced-motion

## Patterns
One section per pattern: purpose, anatomy, states, keyboard, ARIA, copy rules, the
shared/ component that implements it (or "not built yet").
- Data table   - Form and validation messages   - Chip / tag (Mandated, Pool-Aligned,
  Potential Gap)   - Utilisation bar   - Skill gap alert   - Streaming agent progress
- Empty, loading and error states

## Change log
| Date | Change | Feature |
```

## Rules

- Token names are the CSS custom property names, kebab-case with a category prefix
  (`--color-`, `--space-`, `--font-`, `--shadow-`, `--radius-`, `--motion-`). Use semantic
  names (`--color-status-overloaded`), not raw ones (`--red-500`), for anything a component uses.
- Every text and UI colour pair states its contrast ratio; it must meet WCAG 2.2 AA
  (4.5:1 text, 3:1 large text and UI components). Calculate it; do not estimate.
- Every status colour has a matching icon or text rule in its pattern.
- A pattern describes behaviour, not business rules: "overloaded when the API says
  so" (e.g. an `isOverloaded` field), never a threshold calculated in the UI.
