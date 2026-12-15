# Plan: checkpoint-style project steps and a balanced Documents tab

Status: Revised after gate 1 (Q1-Q3 decided). Supersedes in part [redesign §6.2–6.3](../ux/redesign.md#62-project-frame),
[redesign §14.1](../ux/redesign.md#141-blueprint-tab-while-planning-runs-replaces-the-running-and-failed-lines-of-64-states)
(pre-blueprint progress moves to step 1) and [planning-run §5 "Empty, no ready documents"](../ux/planning-run.md).
ADR: [0062](../adr/0062-project-steps-unlock-from-run-state-behind-a-route-guard.md).

## 1. Goal

A project reads as three checkpoints, 1 Requirements, 2 Blueprint, 3 Plan, so a user cannot open a
step that has nothing to show. The Documents page is balanced at every width and its start action
says honestly when it cannot run. While a new run is in progress the old plan stays visible but
cannot be edited.

Acceptance criteria (agreed with the user):
- AC1 Steps show as numbered checkpoints; done steps show a check mark.
- AC2 Blueprint unlocks when the latest run has a blueprint; Plan unlocks when a plan version exists.
- AC3 Locked steps stay visible, greyed, with a lock icon and their name only (the lock is implicit, no reason text); they cannot be clicked.
- AC4 Typing a locked step's URL redirects to the current step (route guard).
- AC5 Live planning progress is always visible on an unlocked step.
- AC6 Documents tab: nothing is covered by the action bar, one scroll root, balanced empty and
  populated layouts, one h2 and at most one h3 per layout, Start planning visibly unavailable
  without a ready document.
- AC7 While the project's latest run is `Running`, the plan shows a note and its edit controls are
  unavailable; the API refuses every plan edit with 409 `Plans.RunInProgress`. When the run ends
  (finishes, fails, is cancelled) or waits for review, editing works again.

## 2. Decisions (gate 1)

- Q1: step 1 and its h2 are "Requirements"; the route stays `/documents`.
- Q2: no auto-navigation when the blueprint is ready: announce and link.
- Q3: the old plan stays open with a note and is read-only while a new run is `Running`. The
  backend enforces it (§3); the UI mirrors it. Nothing enforced it before: the five edit use
  cases save through `NextPlanVersionWriter`, which checked only `VersionStale`.
  `AwaitingBlueprintReview` is a user-controlled pause, so it does not lock (the predicate is
  `IPlanningRunRepository.HasRunningRunAsync`, as in start, retry, decide and deletes).

## 3. Design

Cross-layer: a small backend rule plus web.

- `ReqMapper.Domain/Planning/PlanVersionErrors.cs`: new `RunInProgress` (§4).
- `ReqMapper.Application/Helpers/Plans/NextPlanVersionWriter.cs`: takes `IPlanningRunRepository`
  (a Contracts port, already registered). `SaveAsync` and `SaveContentAsync`, before the stale
  check, return `RunInProgress` when `HasRunningRunAsync(basedOn.Version.ProjectId)`. One choke
  point covers `ChangeTaskEstimateHandler`, `ChangeTaskPinHandler`,
  `ApplyAllocationSuggestionHandler`, `RestorePlanVersionHandler` and `ApplyWhatIfHandler`. Reads,
  compare, export and the AI review/commentary are not edits and stay open.
- Infrastructure, Api: no change (`ErrorType.Conflict` already maps to 409 in `ResultHttpMapping`).
- Web, `features/projects/project-steps.ts` (new, pure): `projectStepsOf(run, hasPlan)` and
  `currentStepOf(run, hasPlan)`; shared by guards and frame so the rules live in one tested place.
- `project-step.guard.ts` (new): `canActivate` on `blueprint` and `plan`. Reads
  `PlanningApiService.getLatest` and `PlanApiService.listVersions` in parallel; locked returns
  `RedirectCommand` to `currentStepOf(...)` with `replaceUrl`. 404 means "no run" / "no plan"; any
  other error redirects to `documents`.
- `project-default-tab.guard.ts` uses the same reads and `currentStepOf`; `defaultTabFor` in
  `project-tab.ts` is replaced by it.
- `shared/ui/step-nav/` (new, presentational) replaces `shared/ui/route-tabs/` (only the frame uses
  it; delete it, fix the comment in `view-layout.ts`). See design-system *Step nav*.
- `project-frame-page`: steps from `projectStepsOf(planning.run(), hasPlan())`; `hasPlan` = the
  `PlanStore` holds a plan. It calls `plan.loadLatest(projectId)` on load and when the run reaches
  `PlanReady`, and no longer resets the plan stores when a new run starts. If the active step
  becomes locked (Start new run on Blueprint), it navigates with `replaceUrl` to `currentStepOf`.
- `documents-tab-page`: hosts `rm-planning-run-panel` for a run with no blueprint phase (`Running`
  in `CheckingScope`/`Analysing`/`DesigningBlueprint`, `Failed` outside the plan stages).
  `startPlanning` stays on the page and focuses the panel heading. Retry and Start new run reuse
  the page's scope dialog. Layout in §6.3.
- `blueprint-tab-page`: remove the `empty` view and the pre-blueprint `run` view (the guard makes
  them unreachable); `run` stays for `ApplyingDecision`…`ReviewingRisks` and failures there.
- `plan-tab-page` / `plan-page-view.ts`: views `loading | failed | missing | plan` (`none`, `run`
  removed). `readOnly = planning.run()?.status === 'Running'` is passed down; every edit entry
  (estimate, pin, apply suggestion, apply what-if, restore version) is hidden or `unavailable`
  when set, and the note shows (§6.2). A 409 `Plans.RunInProgress` from a stale tab shows the
  API message in the existing error slot and re-reads the run.

Why a guard plus a pure function, and why the writer: ADR 0062.

## 4. Contracts

No endpoint is added; the five existing plan-edit endpoints gain one failure.

| Case | Status | ProblemDetails |
|---|---|---|
| plan edit while the project's run is `Running` | 409 | code `Plans.RunInProgress`, "A new planning run is in progress. Edit the plan after it ends." |

```csharp
public static ResultError RunInProgress { get; } = new(
    "Plans.RunInProgress", "A new planning run is in progress. Edit the plan after it ends.", ErrorType.Conflict);
```

Fields the web uses:

| Decision | Source |
|---|---|
| run exists | `GET /api/projects/{id}/planning-runs/latest` 200 vs 404 `Planning.NoRunYet` |
| run phase, read-only | `PlanningRun.status`, `PlanningRun.stage` via `blueprintPhaseOf`, `isPlanInProgress`; `status === 'Running'` |
| plan exists | guard: `GET …/plan-versions` → `versions.length > 0`; frame: `GET …/plan-versions/latest` 200 vs 404 `Plans.NoPlanYet` |
| documents ready | `ProjectDetail.documents[].status` (existing `hasReadyDocuments`) |

New web types (`project-steps.ts`):
```ts
type StepState = 'done' | 'open' | 'locked';
interface ProjectStepState { tab: ProjectTab; state: StepState;
  note: RouteTabNote | null }
```
`shared/ui/step-nav`: `StepNavItem { label; link; state: StepState;
note?: { text; icon? } }`; inputs `label` (nav name), `items`.

**Contract gap (no blocker):** nothing in `ProjectDetail` says a plan exists, so a guarded
navigation costs two GETs. A later `hasPlan` field would remove one.

### Step-state rules (`projectStepsOf`)

`phase = blueprintPhaseOf(run)`; `planStage = isPlanInProgress(run)`.

| Step | Open when | Done when | Note |
|---|---|---|---|
| 1 Requirements | always | `phase !== null` or `planStage` or `hasPlan` | "Needs detail" (warning) on `NeedsClarification`; "Planning…" on pre-blueprint `Running`; "Failed" (warning) on pre-blueprint `Failed` |
| 2 Blueprint | `phase !== null` or `planStage` | `phase === 'approved'` and not `planStage` failed | "Needs review" (warning) on `AwaitingBlueprintReview`; "Planning…" on `Running` in plan stages; "Failed" (warning) on `Failed` in plan stages |
| 3 Plan | `hasPlan` | `hasPlan` | – |

`currentStepOf`, first match wins: no run, `NeedsClarification`, or a pre-blueprint
`Running`/`Failed` → documents; `AwaitingBlueprintReview` or `planStage` → blueprint; `hasPlan` →
plan; Blueprint open → blueprint; else documents. Legacy `BlueprintApproved`/`Completed`: phase
`approved`, so Blueprint is open and done; Plan follows `hasPlan`.

## 5. Flow

1. `/projects/7` → default guard reads run (404) and versions (`[]`) → `documents`.
2. Typed `/projects/7/blueprint` → step guard: locked → redirect `documents`, `replaceUrl`.
3. Start planning → 202 → run panel on Documents, focus its h3; SSE progress; step 1 "Planning…".
4. `AwaitingBlueprintReview`: Blueprint unlocks with "Needs review"; announcer: "The blueprint is
   ready for review."; the action bar offers "Review the blueprint".
5. Approve → plan stages on Blueprint → `PlanReady` → frame loads the plan, Plan unlocks, existing
   effect goes to `/plan`.

Failures: `Failed` in `Analysing` keeps Blueprint locked; the run panel shows "Planning failed" with
Retry; step 1 note "Failed". Plan edit during a run (another tab): 409 `Plans.RunInProgress`.

## 6. UX

### 6.1 Screen map

Requirements `/documents` → Blueprint `/blueprint` → Plan `/plan`. Start new run on Blueprint
returns to Requirements. Routes are unchanged, so bookmarks keep working.

### 6.2 Step nav (frame, replaces route tabs)

Wide and medium (>= 600 px): numbered markers joined by a decorative connector.
```
No run:        (1) Requirements -- (lock) Blueprint -- (lock) Plan
Planning:      (*1) Requirements . Planning... -- (lock) Blueprint -- (lock) Plan
In review:     (v) Requirements -- (*2) Blueprint ! Needs review -- (lock) Plan
Plan ready:    (v) Requirements -- (v) Blueprint -- (v*) Plan
New run after a plan: (*1) Requirements . Planning... -- (lock) Blueprint -- (v) Plan
```
Narrow (< 600 px): three equal columns, marker above a short label; plain notes are
visually hidden (kept in the accessible text); warning icons stay.

Markup and a11y:
- `<nav aria-label="Project steps"><ol>`; each open step is `<a routerLink>` with `routerLinkActive`
  and `ariaCurrentWhenActive="step"`; the active step has the `--color-tab-selected` fill, so it is
  not colour-only.
- Done: decorative check icon plus visually hidden ", done" after the label.
- Locked: a `<span>`, not a link, not in the tab order (no reason text is shown): decorative lock
  icon, label, hidden ", locked". Text `--color-text-muted` (7.3:1 on
  `--color-surface`), no opacity.
- Tab order: open steps left to right, after the header's edit button. Targets >= 24 px.
- Focus (redesign §6.2): arrival focuses h1; a step switch focuses the step's h2.
- A redirect after a lock (Start new run on Blueprint) announces "Planning started. Progress shows
  under Requirements." through the frame's live region and focuses the run panel heading.

Plan while a newer run is `Running`: a status alert above the plan: "A new planning run is in
progress. This plan is read-only until it ends." Edit controls are `unavailable` (focusable,
`aria-disabled`, described by the alert) or hidden where they are row actions; they return when
the run ends. Read, compare and export stay.

### 6.3 Documents tab (`/documents`, `pages/documents-tab-page/`)

Headings: h2 "Requirements" (summary still counts documents); one h3 per layout. "Upload files" and
"Paste text" stop being headings: each block is `role="group"` with a quiet label
(`--font-size-sm`, semibold); the text area's label becomes **"Paste text"** (was "Requirements
text"), so the old h4 + label pair becomes one label.

Empty (>= 1024 px): one block, left-aligned, max width `--size-content-max`, both ways of adding
side by side so it fits 1024x768 without scrolling.
```
| Requirements (h2)                                      0 documents   |
| [Planning run panel: only while a run without a blueprint exists]    |
| No documents yet (h3) - Add a requirements document to start.        |
| +-- Upload files ------------+  +-- Paste text ------------------+   |
| | [drop zone  Choose files ] |  | [text area]         [Add text] |   |
| +----------------------------+  +--------------------------------+   |
| Planning needs at least one ready document.  [Start planning] (unav.)|
```
Grid: `repeat(2, minmax(0, 1fr))`, gap `--space-6`; below 1024 px one column (upload, then paste).

Populated (>= 1024 px): table `minmax(0,1fr)`, Add column `--size-panel-wide`. Header shows
`3 documents`, ready and processing counts; the run panel sits full width above the table when
present; the Add requirements (h3) column holds both blocks. Below 1024 px: table, then Add
requirements; narrow insets as today.

States: loading (frame); empty and populated as drawn; error slot and clarification panel
unchanged; run panel Running / Failed as in planning-run §5.3.

Action bar (shown once the run is read):
- no run or `NeedsClarification`: note + **Start planning** / **Start planning again**,
  `[unavailable]="!hasReadyDocuments()"`, note as `aria-describedby` when unavailable;
- pre-blueprint `Running` or `Failed`: no action bar (actions are in the run panel);
- blueprint in review: link "Review the blueprint"; plan stages: "Open the blueprint"; plan exists
  and no run in progress: "Open the plan".

Start planning is **visibly unavailable** (`unavailable`, `aria-disabled`, focusable, reads the
note), as in intake-clarification; the API's 422 stays as the backstop.

Overlap: `rm-view`'s content row is the one scroll root; the empty layout needs no scrollbar at
>= 768 px tall. The covered Add text is a bug: reproduce at 2000x1100 and fix the cause
(candidates: the tab host's `height:100%` in the frame's `.body`; the paste form's height) so the
last control clears the action bar. No padding hacks.

Keyboard order: steps, run panel, rows, Choose files, Paste text, Add text, Start planning.

### 6.4 Error paths

| Situation | User sees | Next |
|---|---|---|
| Locked URL typed | current step, URL replaced | - |
| Guard read fails | Documents with the existing error slot | Try again |
| `Failed` pre-blueprint / in plan stages | run panel on Documents / on Blueprint | Retry / Start new run |
| `NeedsClarification` | clarification panel, step 1 warning | add detail, Start planning again |
| Start planning 422 | error slot (existing copy) | add a ready document |
| Plan edit 409 `Plans.RunInProgress` | error slot, note appears | wait for the run |

New icon `lock` (Lucide). New token `--size-step-marker` (1.5 rem).

## 7. Tests

Backend (`ReqMapper.Application.Tests`, `ReqMapper.Api.Tests`, `ReqMapper.Domain.Tests`):
- `NextPlanVersionWriter`: running run → `RunInProgress` from `SaveAsync` and `SaveContentAsync`,
  no version added, allocator not called; no running run → unchanged; running run of another
  project does not block; the check runs before `VersionStale`.
- Each of the five handlers: one test per handler returns `RunInProgress` (not a stale or
  validation error) when a run is `Running`; `AwaitingBlueprintReview` does not block.
- API integration: one edit endpoint returns 409 with `code` `Plans.RunInProgress` while a run is
  `Running` and 200 after it ends. Error code and Conflict type pinned in a Domain test.

Web:
- `project-steps.spec.ts`: table over status × stage × `hasPlan` incl. legacy and failures.
- Guard specs: locked redirect with `replaceUrl`; open passes; 404 = none; other errors go to
  documents; default-tab guard updated.
- `step-nav.spec.ts`: named `ol`; `aria-current`; locked is no link and not focusable, with
  ", locked" and no reason text; done has ", done"; narrow hides plain notes visually only.
- Frame: steps from run and plan; NoPlanYet locks Plan; redirect and announcement on lock.
- Documents: run panel for pre-blueprint Running/Failed; start stays; Retry/Start new run;
  `unavailable` + `aria-describedby`; one h2, one h3; "Paste text"; action-bar variants.
- Blueprint/plan tab: removed views gone; `Running` shows the note and disables each edit entry;
  `AwaitingBlueprintReview` does not; a 409 shows the error.
- Layout audit (`write-frontend-tests`): 0 and 3 documents at 390, 1280, 2000×1100: C1, C10, axe
  clean; manual check that Add text clears the action bar.

## 8. Work breakdown (one brief, cross-layer)

1. [developer · add-use-case] `PlanVersionErrors.RunInProgress`; `NextPlanVersionWriter` check
   with `IPlanningRunRepository` (update its constructor wiring and test builders); backend tests
   of §7. Contract and 409 mapping are above; no endpoint or Infrastructure change.
2. [developer · add-angular-feature] `project-steps.ts`, `project-step.guard.ts`, routes, default
   guard on `currentStepOf`; specs.
3. [developer · build-ui-component] `shared/ui/step-nav/`, `lock` icon, `--size-step-marker`;
   delete `route-tabs`; spec.
4. [developer · add-signal-store] frame: plan loaded on load, `hasPlan`, steps, lock redirect and
   announcement; spec.
5. [developer · consume-agent-stream] run panel on Documents, start stays on page, Retry/new run;
   blueprint and plan views trimmed; plan `readOnly` and note; specs.
6. [developer · build-ui-component] Documents layout, headings, `unavailable`, overlap fix; spec.
7. [developer · write-frontend-tests] layout audit and screenshots; update `docs/codebase-tour.md`
   if it names `route-tabs` (`update-codebase-tour`).
8. [developer · docs] Q1/Q3 copy in `docs/ux/projects.md`, `docs/ux/planning-run.md` (step 1
   "Requirements", read-only plan note) and the *Step nav* entry in `docs/ux/design-system.md`
   (the architect left them: other uncommitted work shares those files).

## 9. Risks and open questions

- Risk: two GETs per guarded navigation (contract gap, §4).
- Risk: a long run keeps the plan read-only (accepted, Q3).
- Follow-up for devex-engineer: an audit check "the action bar covers no focusable control".

## 10. ADRs

- [0062 Project steps unlock from run state behind a route guard](../adr/0062-project-steps-unlock-from-run-state-behind-a-route-guard.md)
  (Proposed; now also records the read-only rule).
