# 0036. Built screens are checked by a layout audit in a real browser, against the production build and fixture data

- **Status**: Proposed
- **Date**: 2026-12-01
- **Extends**: [ADR 0034](0034-preview-screenshots-for-the-ux-designer.md) (same tool folder,
  package and browser), [ADR 0004](0004-testing-stack.md) (adds a browser check next to Vitest)

## Context

The redesign's acceptance rules are about layout: one scroll root, opaque sticky surfaces, one
centre line per row, no underline on links at rest, at most four text sizes, nothing truncated at
1280 px. Vitest runs in jsdom, which has no layout engine: it can check that an attribute exists,
but not where a box is or what colour a computed background has. The rules must be testable and
repeatable, and checked at 390, 1280, 1920 and 2560 px in light and dark.

Forces:

- A real browser is needed. `playwright-core` 1.65.1 and the installed Edge are already approved
  for screenshots of previews (ADR 0034).
- The Blueprint and Plan tabs need a planning run, which needs an LLM. The check must not.
- `src/web/package.json` and its lock file are shared with work on `main`; adding packages there
  creates merge conflicts and app dependencies for a developer tool.
- Agents must not leave servers running.

## Decision

We add `audit-app.mjs` to `.claude/tools/preview-shots/`, with no new package.

1. It loads the production build (`npm run build` output) in Edge through `page.route`, at a fixed
   fake origin: app files come from `dist`, unknown paths fall back to `index.html`, `/api/**` is
   answered from JSON fixtures in `.claude/tools/preview-shots/fixtures/app/`, server-sent event
   routes get one fixture event, and every other request is aborted. No server is started.
2. For each fixture scenario and route, at 390×844, 1280×800, 1920×1080 and 2560×1440, light and
   dark, it takes screenshots (top and mid-scroll) into the ignored `out/app/` folder and runs the
   checks listed in [the plan](../plans/ux-redesign.md#5-tests).
3. It prints one line per violation and exits non-zero when any check fails or a page shows an
   error alert. Every wait has a timeout and the browser closes in `finally`.
4. Check logic is a module without Playwright imports, unit tested with `node --test`.
5. `frontend-dev` runs it at the end of each slice and reports it under `Checks:`; `ux-designer`
   reads the screenshots during `ux-review`. It is not part of `npm run test:ci`.

## Alternatives considered

- **`@playwright/test` in `src/web`.** A test runner and browser downloads we do not need, and
  lock-file churn shared with `main`.
- **Vitest browser mode.** Needs `@vitest/browser` and a provider package in the app.
- **jsdom only.** Cannot measure layout or computed colours.
- **A manual check by the scrum-master.** Not repeatable; misses regressions between slices.
- **`axe-core` for WCAG rules.** MPL-2.0, which the dependency policy does not allow without the
  user's approval; WCAG is covered by lint rules, the token contrast tables and a keyboard pass.

## Consequences

- Positive: the layout rules become pass/fail; no app dependency is added; nothing to clean up.
- Negative: fixtures can drift from the API DTOs. The audit fails when a page shows an error, and
  fixtures are updated in the same change as a model. Results depend on the local Edge version.
- Enforcement: `node --test` for the check module, the `Checks:` line of each frontend step, and
  code review of `.claude/tools/**`.
