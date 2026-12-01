# 0037. Decorated Angular classes may have an empty body

- **Status**: Accepted
- **Date**: 2026-12-01
- **Extends**: [ADR 0006](0006-strict-build-and-sdk.md) (strict build, no suppressions)

## Context

The frontend lints with `typescript-eslint`'s `strictTypeChecked` preset. It turns on
`@typescript-eslint/no-extraneous-class`, which reports a class with no instance members. The
rule is useful: a class that holds only static members, or nothing at all, should usually be a
module of plain functions or constants instead.

The UX redesign adds presentational layout components whose whole job is their template slots
and host metadata: [`ActionBar`](../../src/web/src/app/shared/ui/action-bar/action-bar.ts),
[`SummaryLine`](../../src/web/src/app/shared/ui/summary-line/summary-line.ts) and
[`ViewLayout`](../../src/web/src/app/shared/ui/view-layout/view-layout.ts). In Angular such a
component is still a class, marked with `@Component`, and its body is empty because it has no
inputs, outputs or state. The rule flagged all three.

The golden rules forbid suppressing a lint rule in code and forbid fake code that only exists to
satisfy a check. When a rule is wrong for a case, we change the rule in `eslint.config.js` and
record why.

## Decision

We configure the rule in [`src/web/eslint.config.js`](../../src/web/eslint.config.js) as
`'@typescript-eslint/no-extraneous-class': ['error', { allowWithDecorator: true }]`. A class
with a decorator (an Angular component, directive or pipe) may have an empty body. Every other
class is still checked.

## Alternatives considered

- **Add dummy members** to each component: fake code that misleads readers about what the
  component does. Rejected as a shortcut.
- **Disable the rule per line** with `// eslint-disable-next-line`: the project allows no
  suppressions in code, and `reportUnusedDisableDirectives` is on. Rejected.
- **Turn the rule off entirely**: it still catches undecorated static-only or empty classes,
  which should be functions or constants. Rejected because we would lose that check.

## Consequences

- Positive: template-only components stay honest and small; the rule still guards plain classes.
- Negative: an empty decorated class is no longer reported, even if it is accidental. Review
  catches that case; an unused component is also caught by the build and tests.
- Enforcement: the lint rule in `src/web/eslint.config.js`, run by `npm run lint`.
