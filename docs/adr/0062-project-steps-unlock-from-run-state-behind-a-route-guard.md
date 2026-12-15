# 0062. Project steps unlock from run state behind a route guard

- **Status**: Proposed
- **Date**: 2026-12-15
- **Extends**: [ADR 0035](0035-project-sections-as-child-routes-with-one-scroll-root.md) (project
  sections as child routes with one scroll root)

## Context

A project page had three free tabs: Documents, Blueprint and Plan. A user could open Blueprint
or Plan before anything existed there and see an empty page. The user asked for checkpoints:
1 Requirements, 2 Blueprint, 3 Plan, where a step opens only when it has something to show, and
where a typed URL of a locked step goes to the current step instead. The rule must hold for every
way into a step: the step bar, a typed or bookmarked URL, back and forward, and links on other
pages. The API already says enough (the latest run's status and stage, and whether plan versions
exist), but no single field says "a plan exists".

## Decision

We decide step access in one pure function, `projectStepsOf(run, hasPlan)` with
`currentStepOf(run, hasPlan)` in `features/projects/project-steps.ts`, and use it in three places:

- a `canActivate` guard on the `blueprint` and `plan` routes, which reads the latest run and the
  plan-version list and returns a `RedirectCommand` (`replaceUrl`) to the current step when the
  step is locked;
- the default-tab guard of the bare project URL;
- the frame, which renders the steps with the shared `rm-step-nav` (replacing `rm-route-tabs`)
  and moves the user to the current step when the step they are on becomes locked.

Locked steps stay visible, are not links and show only a lock and their name (the lock is implicit). The plan:
[project-checkpoint-steps](../plans/project-checkpoint-steps.md).

A new run after a plan keeps Plan open, because the plan still exists. The old plan is read-only
while the project's run is `Running`. The backend decides: `NextPlanVersionWriter`, which every
plan edit saves through, returns 409 `Plans.RunInProgress` (the same `HasRunningRunAsync` check that
guards start, retry, decide and deletes). The UI only mirrors it by hiding or disabling edit
controls; it holds no rule of its own.

## Alternatives considered

- **Check in each tab page and show an empty state**: what we had; every page repeats the rule and
  a typed URL still lands on an empty page. Rejected.
- **Hide locked steps**: simpler markup, but the user loses the map of what comes next. The user
  chose visible, greyed steps.
- **Add `hasPlan` to `ProjectDetail` first**: saves a request per guarded navigation, but changes
  the API for a UI rule that existing endpoints can already answer. Kept as a later option.

## Consequences

- Positive: one tested rule for the bar, the guards and redirects; tab pages lose unreachable
  views (Blueprint "no run", Plan "no plan").
- Negative: each guarded navigation makes two GET requests; a non-404 failure sends the user to
  Documents, where the existing error slot offers Try again.
- Negative: a long or retried run keeps the plan read-only. `AwaitingBlueprintReview` does not lock,
  because the user controls that pause.
- Later: a new step or a new run status needs a row in `projectStepsOf` and its table test.
- Enforcement: the table-driven `project-steps.spec.ts`, the guard specs and review.
