# 0035. Project sections are child routes of a frame page, and every view has one scroll root

- **Status**: Proposed
- **Date**: 2026-12-01
- **Extends**: [ADR 0018](0018-attribute-selectors-for-components-on-native-elements.md) (new
  shared controls on native elements use attribute selectors)

## Context

The redesign ([docs/ux/redesign.md](../ux/redesign.md) B1, B16, L1 to L3) splits the project
page into three route tabs, Documents, Blueprint and Plan, and asks for exactly one scrolling
element per view. Today one `ProjectDetailPageComponent` shows everything and provides the
stores of the open project (uploads, live document progress, the planning run, the blueprint
draft and the plan), so they stop when the page closes. Pages also use the *Fit-to-screen panel*
pattern, which creates a second scroll area inside the page.

Forces:

- A tab is a URL, so each section can be linked, reloaded and reached with Back.
- Switching tabs must not cancel an upload, close a live stream or lose the user's swap draft and
  review marks.
- Leaving the project must still stop those streams, and the "uploads in progress" guard must still
  ask before leaving.
- Angular route `providers` create an environment injector that is not destroyed when the user
  navigates away, so stores provided there would keep streams open after the project is closed.
- The "one scroll root" rule must hold on every view without each page re-implementing it.

## Decision

1. We make `/projects/:projectId` a frame route. Its component, `ProjectFramePage`, renders the
   header and the route tabs and provides the stores of one open project as **component
   providers**. The child routes `documents`, `blueprint` and `plan` render inside its
   `<router-outlet>` and inject those stores through the outlet's injector. `leaveUploadsGuard`
   stays on the frame route, so switching tabs never triggers it and leaving the project does.
2. The empty child path uses a functional guard, `projectDefaultTabGuard`. It reads the latest run
   through `PlanningApiService` and returns a `RedirectCommand` with `replaceUrl: true` to the tab
   chosen by the pure function `defaultTabFor(status)`: `AwaitingBlueprintReview` goes to
   `blueprint`, `PlanReady` goes to `plan`, anything else (including no run or an error) goes to
   `documents`.
3. Every routed page renders the shared `rm-view` layout. It is the only component that renders an
   element with `data-scroll-root`. `html` and `body` do not scroll; the header, tab bar, summary
   row, error slot and action bar are grid rows outside the scroll root; only the table header is
   `position: sticky`. The details panel body is the one allowed second scroll area. The
   *Fit-to-screen panel* (`FitPanel`, `_fit-panel.scss` and its tokens) is removed.

## Alternatives considered

- **ARIA tabs inside one page, with a query parameter.** No real link per section and Back does not
  move between sections; the spec asks for route tabs.
- **Stores in the `:projectId` route's `providers`.** The injector outlives the visit, so live
  streams and uploads would keep running after the user leaves the project.
- **Root stores keyed by project ID.** Global state that must be cleaned up by hand; harder for a
  newcomer to follow than "the frame owns the project".
- **A `redirectTo` function.** A guard is the documented place for a redirect that needs an
  asynchronous read, and it is easy to unit test with a fake API.

## Consequences

- Positive: each section has a URL; the project's stores live exactly as long as the project is
  open; one component enforces the scroll-root rule for every view.
- Negative: the default-tab redirect costs one extra `GET planning-runs/latest`; the frame page
  takes over the orchestration that `PlanningSectionComponent` does today.
- Later: a new project section is one more child route that injects the same stores.
- Enforcement: `projects.routes.spec.ts` (child routes, guard placement, redirect with
  `replaceUrl`), `view.spec.ts` (one `data-scroll-root`), the browser layout audit of
  [ADR 0036](0036-layout-audit-of-built-screens-in-a-real-browser.md), and code review.
