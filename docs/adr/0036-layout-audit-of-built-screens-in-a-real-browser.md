# 0036. Built screens are checked by a layout audit in a real browser, against the production build and fixture data

- **Status**: Accepted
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
- WCAG 2.2 AA (rule A8) needs an automated check too. Lint covers templates, not the rendered
  page. `axe-core` is the standard rule engine but is MPL-2.0, which the dependency policy allows
  only with the user's approval. The user approved it for this dev-only tool.

## Decision

We add `audit-app.mjs` to `.claude/tools/preview-shots/`. Its only new package is `axe-core`, an
exact-pinned devDependency in that folder's `package.json`, never in `src/web`.

1. It loads the production build (`npm run build` output) in Edge through `page.route`, at a fixed
   fake origin: app files come from `dist`, unknown paths fall back to `index.html`, `/api/**` is
   answered from JSON fixtures in `.claude/tools/preview-shots/fixtures/app/`, server-sent event
   routes get one fixture event, and every other request is aborted. No server is started.
2. For each fixture scenario and route, at 390×844, 1280×800, 1920×1080 and 2560×1440, light and
   dark, it takes screenshots (top and mid-scroll) into the ignored `out/app/` folder and runs the
   checks listed in [the plan](../plans/ux-redesign.md#5-tests).
3. On every page it also injects `axe-core` and runs the WCAG 2.2 AA rule tags (`wcag2a`,
   `wcag2aa`, `wcag21a`, `wcag21aa`, `wcag22aa`). A violation of `serious` or `critical` impact
   fails the audit; `minor` and `moderate` ones are printed only.
4. It prints one line per violation and exits non-zero when any check fails or a page shows an
   error alert. Every wait has a timeout and the browser closes in `finally`.
5. Check logic is a module without Playwright imports, unit tested with `node --test`.
6. `frontend-dev` runs it at the end of each slice and reports it under `Checks:`; `ux-designer`
   reads the screenshots during `ux-review`. It is not part of `npm run test:ci`.

## Alternatives considered

- **`@playwright/test` in `src/web`.** A test runner and browser downloads we do not need, and
  lock-file churn shared with `main`.
- **Vitest browser mode.** Needs `@vitest/browser` and a provider package in the app.
- **jsdom only.** Cannot measure layout or computed colours.
- **A manual check by the scrum-master.** Not repeatable; misses regressions between slices.
- **WCAG without `axe-core`** (lint, contrast tables and a keyboard pass only). Misses rendered
  problems such as missing accessible names after content projection or contrast of real
  composed colours; writing our own rules would be a large, error-prone copy of axe.
- **`axe-core` in `src/web`** (for example through a Vitest helper). It would become an app
  dependency in the shared lock file, and jsdom cannot compute contrast anyway.

## Consequences

- Positive: the layout rules and serious WCAG violations become pass/fail; no app dependency is
  added; nothing to clean up.
- Licence: `axe-core` is MPL-2.0 (file-level copyleft). We neither modify nor ship it to users, so
  it is acceptable for this dev-only tool; it must not move into `src/web` without a new ADR.
- Negative: fixtures can drift from the API DTOs. The audit fails when a page shows an error, and
  fixtures are updated in the same change as a model. Results depend on the local Edge version.
- Enforcement: `node --test` for the check module, the `Checks:` line of each frontend step, and
  code review of `.claude/tools/**`.
