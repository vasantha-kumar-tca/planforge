# UX spec: Planning run (start, live progress, blueprint review, retry, task plan)

- **Status**: Approved (Gate 1) for Day 5a. Sections 5.1 to 5.7 were reviewed (ux-review APPROVE) before Day 5a; the Day 5a changes are marked "Day 5a". Revised after the Day 5a UX and code review: Start new run on the plan view, card layout below 960 px, hours-error focus, dependency labels, 404 copy, focus after approval, reload cue. Synced to the as-built Day 5a screens after the UX review (2026-12-02): "Based on version {n}.", hours text field with `inputmode="decimal"`, 400 fallback copy, "Level {n}+", people list stacked at every width, project-gone 404 named as `Projects.ProjectNotFound`.
- **Plan**: backlog 4c, [day4-architect-checkpoint.md](../plans/day4-architect-checkpoint.md) §1, §3.2 (HTTP, SSE, Angular), §4 (statuses, failure and retry). The start route and `PlanningRunResponse` also come from [day4-workflow-analyst.md](../plans/day4-workflow-analyst.md) §3. Day 5a: [day5a-tasks-allocator.md](../plans/day5a-tasks-allocator.md) §3.2 (plan versions, `PlanReady`, new stages), §4. Day 5b: [day5b-matcher-suggestions.md](../plans/day5b-matcher-suggestions.md) §3.2 (pins, suggestions, commentary), §4, §7 (decided by the user).
- **Module**: Guided Planning Wizard, checkpoint 1 (tech blueprint review) and checkpoint 2 (plan version 1; every estimate edit creates a new version). Sits on the project detail page of [projects.md](projects.md) §5.2.
- **Design system**: [design-system.md](design-system.md). Reused: Panel, Button, Processing status, Progress bar, Dialog, Confirm dialog, Status message, Inline alert, Empty/loading/error states, Skill chip, Form field. New: *Origin tag chip* and *Potential gap badge* (outline existed; now detailed in §5.5), *Run panel*. No new colour value (see §7).

- **Project steps (Approved, gate 1, 2026-12-15)**: the planning run is shown across the project's
  steps ([plan](../plans/project-checkpoint-steps.md), [Step nav](design-system.md#step-nav)).
  Where this spec says "Planning section" or h2 "Planning", progress before a blueprint shows on
  step 1 **Requirements** (route `/documents`, run panel above the documents); blueprint review
  and plan-stage progress show on step 2 Blueprint; the plan on step 3 Plan. When a blueprint is
  ready the app does **not** navigate: step 2 unlocks with "Ready to approve" (neutral, no warning icon), the live region says
  "The blueprint is ready for review." and the Requirements action bar links "Review the
  blueprint". The old plan stays visible and is **read-only only while the latest run is
  `Running`** (see §5.8, "Plan while a run is in progress").

## 1. Users and jobs

- **User role**: delivery manager / architect (from the backlog item).
- "When my requirements documents are ready, I want to start planning, so PlanForge proposes a technology per layer."
- "While the run works, I want to see which stage it is in, so I know it is not frozen."
- "When the proposal is ready, I want to see each choice with its origin, pool coverage and evidence, so I can trust it or swap it before approving." (checkpoint 1)
- "When a run fails, I want to know why and retry from where it stopped, or start again."

## 2. Journey

```mermaid
flowchart TD
    Entry["Entry: project detail /projects/:projectId"] --> Latest["Planning panel: loading GET /latest"]
    Latest -- "404 NoRunYet" --> Empty["Empty: Start planning"]
    Latest -- "200" --> ByStatus{{"status?"}}
    Latest -- "error" --> LErr["Error + Try again"]
    LErr --> Latest
    Empty -- "Start planning" --> Running
    Empty -- "409 / 422" --> Empty
    ByStatus -- Running --> Running["Run panel: Analysing n of N, then DesigningBlueprint (live SSE)"]
    ByStatus -- AwaitingBlueprintReview --> Review
    ByStatus -- BlueprintApproved --> Approved["Older approved run (read-only): Start new run"]
    ByStatus -- PlanReady --> Plan["Plan version n: GET plan-versions/latest"]
    ByStatus -- Failed --> Failed["Failed: message"]
    ByStatus -- Completed --> Legacy["Older run: Start new run"]
    Running -- "SSE lost" --> Stale["Stale: Reconnecting, then Refresh status"]
    Stale -- "back / Refresh" --> Running
    Running -- "event AwaitingBlueprintReview" --> Review{{"Checkpoint 1: review blueprint"}}
    Running -- "event Failed" --> Failed
    Review -- "swap (Mandated needs confirm dialog)" --> Review
    Review -- "Approve blueprint: 202" --> Applying["Running: applying decision (SSE reconnect)"]
    Review -- "400 / 409" --> Review
    Applying -- "stage DecomposingTasks" --> Tasks["Running: Breaking work into tasks"]
    Tasks -- "stage AllocatingCapacity" --> Alloc["Running: Assigning people within capacity"]
    Alloc -- "event PlanReady" --> Plan
    Tasks -- "Failed (TasksInvalid)" --> Failed
    Applying -- "Failed" --> Failed
    Plan -- "Edit estimate: 201" --> Plan2["Plan version n+1"]
    Plan -- "400" --> Plan
    Plan -- "409 stale: reload latest" --> Plan
    Plan2 --> Plan
    Plan -- "Start new run: 202" --> Running
    Plan -- "Start new run: 409 / 422" --> Plan
    Plan -- "load error" --> PErr["Error + Try again"]
    PErr --> Plan
    Failed -- "canRetry: Retry 202" --> Running
    Failed -- "not resumable: Start new run" --> Running
    Approved -- "Start new run" --> Running
    Plan --> Exit["Exit: Day 5b suggestions and Day 6 dashboard (not available yet)"]
```

Checkpoint 1: the user reviews the proposed blueprint and may swap choices; approving continues the same run (Day 5a): PlanForge breaks the work into tasks and assigns people within capacity. No rejection action exists in v1 (the contract is approval only; see §7). Checkpoint 2 (Day 5a): the run ends as *Plan ready* with plan version 1; the user reviews tasks, assignments and utilisation and may edit an estimate inline; each saved edit creates a new plan version, recalculated by the API with no model call. The run is a background job: the user may leave the page and return; `GET /latest` restores the state and, if Running, the stream reopens. A paused run (awaiting review) waits indefinitely and survives an API restart. A run approved before Day 5a is not continued: the user starts a new run.

## 3. Screen map

| Screen | Route | Page component | Purpose |
|---|---|---|---|
| Planning section of project detail | `/projects/:projectId` (existing, `features/projects/projects.routes.ts`) | `pages/project-detail-page/` (existing smart page; provides `planning-run.store`) | start, watch, review, approve, retry |

No new route. The section shows one of six **states of the run**, each a presentational component under `features/projects/components/`: `planning-start-panel` (empty), `planning-run-panel` (Running, stale, failed), `blueprint-review` (awaiting review), `blueprint-summary` (older approved run, read-only), plus the swap dialog. Day 5a adds the sixth state, **Plan ready** (§5.8), built from `plan-summary`, `task-breakdown` (with the inline estimate editor) and `utilisation-summary`. The page also provides `plan.store`. Titles and the dialogs stay as in projects.md.

## 4. Errors and recovery

API messages are shown verbatim from ProblemDetails `detail` (ProblemDetails `errors.<key>[0]` for 400 validation); codes are never shown.

| Situation | What the user sees | What they can do |
|---|---|---|
| `GET /latest` network or 5xx | Error state "Could not load planning" + "The PlanForge API did not respond. Check that it is running, then try again." | **Try again** |
| `GET /latest` 404 `Planning.NoRunYet` | Not an error: the empty state | **Start planning** |
| Start `404` `Projects.ProjectNotFound` (project gone) | Inline alert "This project no longer exists." | Back to projects |
| Start `409` (run active or lost race) | Inline alert with the API message; the panel reloads `GET /latest` and shows the active run | Watch the run |
| Start `422` (no ready documents) | Inline alert with the API message | Add or wait for documents; Start planning again |
| Start network or 5xx | Inline alert "Could not start planning. Try again." | Start planning |
| SSE drops | Row keeps the last stage; after 3 failed reconnects (same constant as document streams): "Live progress lost. The run may still be going." + **Refresh status** | Refresh status (`GET /{runId}`, reopens stream) |
| `GET /{runId}` 404 | Empty state again; status "The planning run no longer exists." | Start planning |
| `GET /blueprint` 409 `Planning.NoBlueprintYet` | Inline alert with the API message in the review area | Refresh status |
| `GET /blueprint` network or 5xx | Error state "Could not load the blueprint" + message from above | **Try again** |
| Approve `400` `Planning.MandatedSwapNotConfirmed` | Inline alert with the API message; the Mandated swap row is marked "Confirm this swap" and opened in the dialog | Confirm, or undo the swap; Approve again |
| Approve `400` `Planning.UnknownBlueprintLayer` | Inline alert "The blueprint changed. Refresh it and review again." (UI copy; API message in `detail` is shown below it) | **Refresh blueprint** |
| Approve `400` validation (`errors.technology` / `errors.skillName`) | Message under the field in the swap dialog and in the error summary; shown at the swap row if the dialog is closed | Fix, Save swap |
| Approve `409` `Planning.RunNotAwaitingReview` | Inline alert with the API message; panel reloads `GET /latest` | Read the current state |
| Approve `409` `Planning.RunAlreadyActive` | Inline alert with the API message; panel reloads and shows the run | Watch the run |
| Approve `404` | Empty state; status "The planning run no longer exists." | Start planning |
| Approve network or 5xx | Inline alert "Could not approve the blueprint. Your swaps are still here. Try again." | **Approve blueprint** again |
| Run `Failed`, `canRetry` true | Failure panel (`role="alert"`) with `failure.message` | **Retry** |
| Run `Failed`, `canRetry` false or `failure.code` = `CheckpointNotResumable` | Failure panel (`role="alert"`): `failure.message`, then "This run cannot be resumed. Start a new run." | **Start new run** |
| Retry `409` `Planning.RunNotFailed` or `RunAlreadyActive` | Inline alert with the API message; reload `GET /latest` | Read the new state |
| Retry `409` `Planning.RunNotResumable` | "This run cannot be resumed. Start a new run." (API message) replaces the Retry button | **Start new run** |
| Retry `404` | As Approve `404` | Start planning |
| Retry network or 5xx | Inline alert "Could not retry. Try again." | Retry |
| Start new run `409` / `422` | as Start above | as above |
| Run status `Completed` (4b runs) | Panel with heading "Older run": "This run was created before blueprint review existed." + "Start a new run." (no blueprint) | **Start new run** |
| Day 5a: run status `BlueprintApproved` (approved before task planning) | Read-only approved blueprint (§5.6) with the note "This run was approved before task planning was available. Start a new run to get tasks." and the hint "A new run analyses your documents again." | **Start new run** |
| Day 5a: Run `Failed` at `DecomposingTasks` (`TasksInvalid`) | Failure panel as §5.7 with `failure.message`; Retry re-runs only the task step | **Retry** (or Start new run when not resumable) |
| Day 5a: `GET plan-versions/latest` network or 5xx | Error state "Could not load the plan" + "The PlanForge API did not respond. Check that it is running, then try again." | **Try again** |
| Day 5a: `GET plan-versions/latest` 404 `Plans.NoPlanYet` while status is `PlanReady` | Error state "The plan could not be found." + "Refresh status to check the run." | **Refresh status** |
| Day 5a: Estimate `400` `Plans.EstimateOutOfRange` (or any other 400 on the estimate) | Message under the hours field: `errors.estimatedHours[0]`, else API `detail`, else the fallback "Enter a valid number of hours."; editor stays open with the typed value | Fix the value, **Save**; or **Cancel** |
| Day 5a: Estimate `400` `Plans.UnknownTask` | Inline alert above the table "This task is no longer in the plan. The latest plan is shown." (API message below); the plan reloads and the editor closes | Edit another task |
| Day 5a: Estimate `409` `Plans.VersionStale` | Inline alert above the table "The plan changed while you were editing. Your change was not saved. The latest version is shown."; the plan reloads, the editor closes | Edit again on the latest version |
| Day 5a: Estimate `404` `Plans.VersionNotFound` | Same alert as `409`; the plan reloads; if the reload also fails, the Error state above | Edit again / **Try again** / **Refresh status** |
| Day 5a: Estimate `404` `Projects.ProjectNotFound` (the project was deleted; the UI treats any `404` other than `Plans.VersionNotFound` the same way) | Inline alert (`role="alert"`) above the table "This project no longer exists. Your change was not saved." with the link **Back to projects**; the editor closes; no reload | **Back to projects** |
| Day 5a: Estimate value is not a plain decimal (digits with an optional decimal point; no sign, no exponent; client check, no request) | Message under the hours field "Enter a number of hours."; editor stays open with the typed value | Fix the value, **Save**; or **Cancel** |
| Day 5a: Estimate network or 5xx | Inline alert "Could not save the estimate. Your value is still here. Try again."; editor stays open | **Save** again, or Cancel |
| Day 5a: Start new run from the plan view (Plan ready) or an older approved run: `404`, `409`, `422`, network or 5xx | Same behaviour and copy as Start above: `404` "This project no longer exists." + Back to projects; `409` API message, then `GET /latest` reloads and shows the active run; `422` API message; network or 5xx "Could not start planning. Try again." In the plan view the alert (`role="alert"`) sits in the alert area above the table and is described by the button | as Start above; **Start new run** again |
| Day 5b: `POST commentary` `503 Plans.CommentaryLlmUnavailable` | Commentary panel: "Explanations unavailable." + "The language model did not answer. The plan is complete without them." The plan stays usable | **Try again** |
| Day 5b: `503 Plans.CommentaryLlmNotConfigured` | "Explanations unavailable." + "No language model is set up for the Resource Matcher. The plan is complete without them." | none needed; pins and estimates still work |
| Day 5b: `503 Plans.CommentaryInvalid` (verifier rejected the answer) | "Explanations unavailable." + "The explanations did not match the plan, so none are shown." | **Try again** |
| Day 5b: `POST commentary` network or other 5xx | "Explanations unavailable." + "Could not reach the PlanForge API." | **Try again** |
| Day 5b: `POST commentary` `404 Plans.VersionNotFound` | Nothing extra: the plan reloads `GET latest` silently and requests commentary for it | none |
| Day 5b: Apply or pin `409 Plans.VersionStale`, or `404 Plans.VersionNotFound` / `Plans.SuggestionNotFound` | Alert (`role="alert"`) in the alert area "The plan changed before your change was saved. Nothing was applied. The latest version is shown."; the plan reloads (5a Reloading state); a pin dialog closes | Apply or pin again on the latest version |
| Day 5b: Pin `400` (unknown task, person not in the pool, task not pinned) | Pin dialog: API `detail` under the Person field (fallback "This pin could not be saved."), dialog stays open. Unpin: same text as an alert in the alert area | Choose another person, or Cancel |
| Day 5b: Apply or pin `404 Projects.ProjectNotFound` | As the 5a estimate row: "This project no longer exists. Your change was not saved." + Back to projects | **Back to projects** |
| Day 5b: Apply or pin network or 5xx | Apply: alert "Could not apply the suggestion. Try again." Pin dialog: "Could not save the pin. Try again." in the dialog. Unpin: "Could not remove the pin. Try again." in the alert area | Same button again |

## 5. Screens

### 5.1 Planning section, layout (inside `/projects/:projectId`, `pages/project-detail-page/`)

The section is a full-width **Planning** panel placed after the project header and status region, **before** the Documents/Add requirements grid, so the main next step is first. Documents stay first inside the grid as in projects.md; only the Planning panel is new above them. Tab order: ... Back, Edit, **Planning controls**, then documents.

```
+----------------------------------------------------------------------------------+
| h2 Planning                                                                      |
| [state area: one of 5.2 / 5.3 / 5.4 / 5.6 / 5.7 / 5.8]                               |
+----------------------------------------------------------------------------------+
| Documents + Add requirements (unchanged)                                         |
+----------------------------------------------------------------------------------+
```

**Components**

| Component | Kind | Inputs (DTO field) | Outputs |
|---|---|---|---|
| `project-detail-page` | page (smart) | `planning-run.store`: run (`PlanningRun`), blueprint (`TechBlueprint`), load/stream/decision/retry state, swaps draft | calls `loadLatest()`, `startRun()`, `retry()`, `startNewRun()`, `refreshStatus()`, `approve()`, `loadBlueprint()` |
| `planning-start-panel` | presentational | `hasReadyDocuments` (derived from the documents' `status` already on the page), `busy`, `error` | `startRequested` |
| `planning-run-panel` | presentational | `status`, `stage`, `chunksAnalysed`, `chunkTotal`, `failure` (`PlanningFailure`), `canRetry`, `streamState` (`live \| reconnecting \| lost`), `busy`, `error` | `retryRequested`, `startNewRequested`, `refreshRequested` |
| `blueprint-review` | presentational | choices (`TechChoice[]`), swaps draft, `busy`, `error` | `swapRequested` (layer), `swapUndone` (layer), `approveRequested` |
| `blueprint-choice` | presentational | one `TechChoice`, pending swap or null | `swapRequested`, `swapUndone` |
| `swap-choice-dialog` | presentational (uses `rm-dialog`) | layer, current technology, current origin, field errors | `swapSaved` (`ChoiceSwap` minus confirmation), `cancelled` |
| `blueprint-summary` | presentational | choices (`TechChoice[]`), `approvedAt`; Day 5a: shown only for an older approved run | `startNewRequested` |
| Day 5a: `plan-summary` | presentational, `features/projects/components/` | `number`, `createdAt`, `estimateChange` (`EstimateChange` or null), `totals` (`PlanTotals`), task titles for the change line (`tasks[].title`), `busy` (start in flight), `reloading` (plan reload in flight), `startError` | `startNewRequested` (the secondary **Start new run** button, §5.8) |
| Day 5a: `task-breakdown` | presentational | tasks (`PlanTask[]`: `taskId`, `title`, `layer`, `skillName`, `minimumProficiency`, `estimatedHours`, `dependsOn`, `assignments`, `unassignedReason`), `maxTaskHours` (`policy.maxTaskHours`), `editingTaskId`, `saving`, `fieldError`, `focusTaskId`, `reloading` (plan reload in flight, §5.8), `versionNumber` (current plan `number`) | `editStarted` (taskId), `editCancelled`, `estimateSaved` (`{ taskId, estimatedHours }`) |
| Day 5a: `utilisation-summary` | presentational | members (`MemberUtilisation[]`: `memberName`, `weeklyCapacity`, `leaveHours`, `availableHours`, `assignedHours`, `utilisationPercent`), `projectWeeks` | none |
| Day 5b: `task-breakdown` (additions) | presentational | per task `pinnedMemberId`, `pinnedMemberName`, the two pin `unassignedReason` values; `changeBusy` (an apply or pin in flight) | `pinRequested` (taskId), `unpinRequested` (taskId) |
| Day 5b: `pin-task-dialog` | presentational, `features/projects/components/` (uses `rm-dialog`, `rm-select-field`) | task (`taskId`, `title`, `pinnedMemberId`), people (`members[]`: `memberId`, `memberName`), `saving`, `error` | `pinSaved` (`{ taskId, memberId }`), `cancelled` |
| Day 5b: `allocation-commentary` | presentational, `features/projects/components/` | `commentaryState` (`CommentaryViewState`), `unavailableCode` (the 503 `code`, or null for network), `commentary` (`PlanCommentary`: `explanations`, `suggestions`, `rejected`), task titles (`tasks[].taskId`, `title`, display lookup only), `applyingSuggestionId`, `changeBusy` | `applyRequested` (suggestionId), `retryRequested` |
| `origin-tag`, `potential-gap-badge` | presentational, `shared/ui/` | `origin` (`OriginTag`); `potentialGap` (boolean) | none |
| `rm-confirm-dialog`, `rm-processing-status`, `rm-progress-bar`, `rm-empty-state`, `rm-loading-state`, `rm-error-state`, `rm-status-message`, `rmButton` | existing, `shared/ui/` | as in design system | |

The page holds the draft of swaps and sends it in one `POST blueprint-decision`; the UI decides nothing about origin, holder counts or gaps.

### 5.2 Empty and loading (no run yet)

```
+------------------------------------------------------------+
| h2 Planning                                                |
| (loading) spinner  Loading planning...                     |
|--- or, after 404 ------------------------------------------|
| h3 No planning run yet                                     |
| PlanForge reads your ready documents and proposes a        |
| technology per layer. You review it before anything else.  |
| [Start planning]    (disabled-looking text: see below)     |
+------------------------------------------------------------+
```

| State | When | What is shown |
|---|---|---|
| Loading | `GET /latest` in flight | loading state "Loading planning…" (label in the page status region) |
| Error | request failed | error state, §4 |
| Empty | `404 Planning.NoRunYet` | the panel above |
| Empty, no ready documents | no document row on the page has `status` Ready | **Changed (approved, gate 1, [project-checkpoint-steps §6.3](../plans/project-checkpoint-steps.md#63-documents-tab-documents-pagesdocuments-tab-page)):** button is `unavailable` (`aria-disabled`, focusable; the API's `422` stays as backstop). Was: button stays active (the API decides, `422`); hint under it "Planning needs at least one ready document. Add requirements below." |
| Starting | `POST` in flight | button busy "Starting…" |

**Interactions**: Start planning → busy → `202` → store reconnects SSE, panel moves to 5.3. Failures: §4.
**Keyboard and focus**: Tab reaches Start planning; Enter/Space activates. On `202` focus moves to the run panel's heading (`h3`, `tabindex="-1"`). On a start error focus stays on the button; the alert is `role="alert"` and described by the button (`aria-describedby`).
**Copy**: "No run yet" heading as drawn; button **Start planning**; busy **Starting…**.

### 5.3 Run panel, Running (and stale)

```
+------------------------------------------------------------+
| h2 Planning                                                |
| h3 Planning is running                                     |
|  (o) Analysing documents      3 of 10 parts   [####-----]  |
|  ( ) Designing technology blueprint  Waiting               |
|  Live updates on.   (or: Reconnecting...)                  |
+------------------------------------------------------------+
```

Stage list uses *Processing status*: Analysing (kind `running`, with chunk text and a bar) and Designing blueprint. Which stage is current comes from `stage`; "done" for Analysing when `stage` is `DesigningBlueprint`; "waiting" for later ones. The bar shows `chunksAnalysed` of `chunkTotal` as text "3 of 10 parts" and the bar value from those two fields (the API gives both; no percentage is computed by the UI beyond the bar's fill, which the shared bar takes as value and max, see §7). When `chunkTotal` is 0 or missing, no bar, text "Preparing…". DesigningBlueprint has no measurable progress: text only, no bar.

| State | When | What is shown |
|---|---|---|
| Analysing | `status` Running, `stage` Analysing | as drawn |
| Designing | `status` Running, `stage` DesigningBlueprint | Analysing done (check), Designing running, text "Designing technology blueprint…" |
| Applying decision | `status` Running after Approve | heading "Applying your decision…", no stage list (stage `ApplyingDecision`, see §7.1) |
| Decomposing tasks (Day 5a) | `status` Running, `stage` DecomposingTasks | list: "Blueprint approved" (done, check), "Breaking the work into tasks…" (running, text only, no bar), "Assigning people within capacity" (Waiting). Heading stays "Planning is running" |
| Allocating capacity (Day 5a) | `status` Running, `stage` AllocatingCapacity | "Breaking the work into tasks" done, "Assigning people within capacity…" running (text only), no bar |
| Live | stream open | "Live updates on." |
| Reconnecting | stream dropped, retrying | last stage kept; line "Reconnecting…" (text, no alert, nothing announced) |
| Lost | 3 failed reconnects | "Live progress lost. The run may still be going." + **Refresh status** |

**Interactions**: leaving the page does not stop the run. Refresh status → busy "Refreshing…" → `GET /{runId}` and a new stream.
**Keyboard and focus**: the only control is Refresh status (Tab). Focus never moves on stage changes; the one exception is arrival at Plan ready, under the rule in §5.8. After Refresh, focus stays on the button; if it disappears (live again), focus moves to the panel heading.
**Announcements** (polite region, `role="status"`, persistent): "Analysing documents." once when the run starts; "Designing the technology blueprint." on the stage change; "The blueprint is ready for your review." when status becomes AwaitingBlueprintReview; Day 5a: "Breaking the work into tasks." on DecomposingTasks, "Assigning people within capacity." on AllocatingCapacity, "Plan version 1 is ready." when status becomes PlanReady; "Live progress lost." on Lost. Chunk counts are never announced; the progress bar has an accessible name "Analysis progress" and exposes its value.
**Responsive**: stage rows stack; at narrow the bar takes its own full-width line. No sideways scroll at 320 px.

### 5.4 Checkpoint 1: blueprint review (`status` AwaitingBlueprintReview)

```
+----------------------------------------------------------------------+
| h2 Planning                                                          |
| h3 Review the technology blueprint                                   |
| Check each choice. You can swap a technology before approving.       |
| 2 swaps pending                                       [Approve blueprint] |
|----------------------------------------------------------------------|
| ul "Technology choices" (API order: Mandated, Preferred, the rest)   |
|  Hosting                                                             |
|  Azure App Service   [lock Mandated] [!] Potential gap               |
|  Skill: Azure   Pool holders: 2                                      |
|  Why: one-line rationale                                             |
|  Evidence (details, closed): "Quote text..."  spec.pdf, Page 2       |
|  [Swap Hosting]                                                      |
|----------------------------------------------------------------------|
|  Database                                                            |
|  PostgreSQL  [Pool-Aligned]  Skill: SQL  Pool holders: 4 ...         |
|  Swapped (pending): MongoDB, skill MongoDB                           |
|  Holder count and gap are known after you approve.                   |
|  replaces PostgreSQL (Pool-Aligned)   [Edit swap] [Undo swap]        |
+----------------------------------------------------------------------+
```

**Regions**: heading and intro; pending-swap count and the primary **Approve blueprint** button (top right; at narrow, full width after the list as well as before: one button only, placed under the intro); the choices list. Each choice is an `li` with the layer as an `h4`.

**Each choice shows**: layer; technology; origin tag chip (text always); Potential gap badge only when `potentialGap` is true; skill (`skillName`); "Pool holders: {poolHolderCount}" (text "No pool holders" for 0); rationale; evidence list inside `<details>` named "Evidence ({n})" (hidden when empty; absent for user-chosen). Each evidence item: quote as plain text in a `blockquote`, then "{documentName}, {location}". Order is the API's order, not re-sorted.

**Swapped choice (draft)**: the row shows the new technology and skill, an origin-less line "Your choice" (no tag, no count, no gap), the text "Holder count and gap are known after you approve.", and "replaces {old technology} ({old origin})". Buttons **Edit swap** and **Undo swap**. At most one swap per layer (a second swap edits the first).

**Swap dialog** (`rm-dialog`, form size): title "Swap {layer} technology"; intro "Current choice: {technology} ({origin})."; fields **Technology** and **Skill name** (text fields, both required, hint "1 to 100 characters"; the character limits are checked by the API, the UI shows its message under the field and does not count); buttons Cancel, **Save swap**. Initial focus: Technology. If the current choice's origin is `Mandated`, the dialog shows a warning panel (icon + text): "{technology} is Mandated by your requirements. Swapping it goes against the document." with a checkbox **I confirm I want to replace this Mandated choice** (required before Save swap; `mandatedSwapConfirmed` is then sent true). Below the fields, an optional suggestion chat proposes alternatives and fills the fields on pick: [swap-suggestions.md](swap-suggestions.md).

**Mandated confirm dialog** (`rm-confirm-dialog`): after Save swap on a Mandated choice, title "Replace Mandated technology {technology}?", text "Your requirements mandate {technology}. If you approve, the blueprint uses {new technology} instead, and this is recorded as a replaced Mandated choice.", buttons **Cancel** (initial focus) and **Replace Mandated choice** (danger). Without confirming, the swap is not added. The checkbox in the swap dialog is therefore not shown; the confirm dialog is the explicit confirmation (decision: one confirmation, the dialog; see §7).

| State | When | What is shown |
|---|---|---|
| Loading | `GET /blueprint` in flight | loading "Loading the blueprint…" |
| Error | request failed or 409 | §4 |
| Populated | `AwaitingBlueprintReview` | wireframe |
| Approving | `POST` in flight | Approve busy "Approving…", swap buttons inactive (`aria-disabled`) |
| Approve error | §4 | inline alert above the button, `role="alert"`, focus stays on Approve |
| No swaps | draft empty | count line hidden |

**Interactions**: Swap → dialog → Save swap → (Mandated: confirm dialog) → choice shows pending swap, count updates. Undo swap → choice returns to its proposed state. Approve blueprint → `POST blueprint-decision` with the swaps → `202` → panel shows 5.3 "Applying your decision…" and reopens SSE → stages DecomposingTasks and AllocatingCapacity (5.3) → status PlanReady → 5.8. (Day 5a: the run no longer stops at BlueprintApproved.)

**Keyboard and focus**: Tab: Approve blueprint → per choice: Evidence summary (if any), Swap/Edit/Undo. Evidence `<details>` toggles with Enter/Space. Dialog: focus trap, Escape cancels (ignored while busy). After Save swap or Cancel: focus returns to that choice's Swap/Edit button. After Undo swap: that choice's Swap button. After a failed Approve: focus stays on Approve. After a successful Approve: focus moves to the run panel heading. Announced politely: "Swap saved for {layer}.", "Swap undone for {layer}.", "{n} swaps pending." Not announced: evidence toggles.

**Responsive**: wide: two-line rows (technology and chips on line one; skill, holders, rationale on line two); narrow: stacked, buttons equal width, Approve full width. Chips wrap, never truncate.

**Copy**: heading "Review the technology blueprint"; intro "Check each choice. You can swap a technology before approving. Approving continues the run: PlanForge then breaks the work into tasks and assigns people."; buttons **Approve blueprint**, **Swap {layer}**, **Edit swap**, **Undo swap**, **Save swap**; pending note "Holder count and gap are known after you approve."

### 5.5 Origin tag chip and Potential gap badge (shared patterns)

- **Origin tag chip**: a soft rectangle like the Skill chip (`--radius-sm`, `--color-surface-muted`, `--color-border`, `--font-size-xs`, min height 24 px) with an icon and the text. Text is `--color-text` (14.5:1 / 11.7:1 on the chip fill). Icon colour per origin, decorative, `aria-hidden`:

| Origin | Text | Icon | Icon token (alias, no new value) |
|---|---|---|---|
| Mandated | Mandated | lock | `--color-tag-mandated` = `--color-primary` |
| Preferred | Preferred | star | `--color-tag-preferred` = `--color-primary` |
| PoolAligned | Pool-Aligned | check | `--color-tag-pool-aligned` = `--color-success` |
| Recommended | Recommended | lightbulb | `--color-tag-recommended` = `--color-text-muted` |

- **Potential gap badge**: same shape, `--color-status-gap` (= `--color-status-warning`, 5.3:1 / 8.6:1 on `--color-surface`; 4.5:1 / 7.5:1 on `--color-surface-muted`), warning icon and the text "Potential gap" in `--color-text`. Shown only when the API's `potentialGap` is true. The tag text carries the meaning; colour only repeats it. Accessible text of the chip equals its visible text. Not focusable. Implementations: `shared/ui/origin-tag/`, `shared/ui/potential-gap-badge/`.

### 5.6 Older approved run (`status` BlueprintApproved; Day 5a changes marked)

Day 5a: only runs approved before task planning reach this state. They are not continued. The note replaces "Task breakdown comes next" and **Start new run** is the primary action.

```
+----------------------------------------------------------------------+
| h2 Planning                                                          |
| h3 Blueprint approved   (approved {approvedAt, d MMM y, HH:mm})      |
| (i) This run was approved before task planning was available.        |
|     Start a new run to get tasks. A new run analyses your documents  |
|     again.                                          [Start new run]  |
|----------------------------------------------------------------------|
| ul "Approved technology choices" (read-only, same rows as 5.4)       |
|  Hosting   AWS   [Pool-Aligned]  Skill: AWS  Pool holders: 1         |
|            replaces Azure App Service (Mandated)                     |
|  ...                                                                 |
+----------------------------------------------------------------------+
```

Same row layout as review, with no buttons. A replaced choice shows "replaces {replaces.technology} ({replaces.origin})" and, when `replaces.origin` is Mandated, the extra text "Mandated swap confirmed" when `mandatedSwapConfirmed` is true. Recalculated tag, holder count and gap are shown as the API returns them. No "Start task breakdown" button (do not fake it). **Start new run** sits in the note (its `409`/`422` per §4); busy "Starting…"; on `202` focus moves to the run panel heading.

| State | When | What is shown |
|---|---|---|
| Loading / Error | `GET /blueprint` | as 5.4 |
| Populated | BlueprintApproved | as drawn |

**Keyboard and focus**: Tab: Start new run → evidence summaries. This state is only reached by loading the page (a run approved before Day 5a), so focus does not move on arrival. Approving a blueprint no longer ends here: after a successful Approve, focus goes to the run panel heading (§5.4). If the run reads back as something other than Running, focus goes to the heading of the view that renders (approved blueprint summary, blueprint review, plan summary, or error state). If no such view renders (the view becomes empty, or the run is dismissed), no focus move is pending, so a later render never takes focus. The run goes on to Plan ready (§5.8). **Copy**: "This run was approved before task planning was available. Start a new run to get tasks." and "A new run analyses your documents again."

### 5.8 Plan ready: plan version, task breakdown, utilisation (Day 5a, `status` PlanReady)

Shown in the Planning panel when `status` is `PlanReady`. The page loads `GET plan-versions/latest`. Out of scope: Resource Matcher explanations and suggestions (Day 5b), dashboard (Day 6). Unassigned tasks show the reason only, no recommendation.

```
+----------------------------------------------------------------------------------+
| h2 Planning                                                                      |
| h3 Plan version 2   Created {createdAt, d MMM y, HH:mm} · Based on version 1.  |
|                                                              [Start new run]    |
| Changed estimate of "Build login form" from 40 h to 24 h.   (only when edited)   |
| Estimated 420 h   Assigned 380 h   Unassigned 40 h (1 task)                      |
| (!) 1 task is unassigned. See the table.        (only when unassignedTaskCount>0)|
|----------------------------------------------------------------------------------|
| [alert area: save / conflict messages, role="alert"]                             |
| h4 Tasks     table caption "Task breakdown, plan version 2"                      |
| ID | Task (layer)        | Skill, level | Depends on      | Hours | Assigned to  | Edit|
| T1 | Login form          | Angular      | None            | 24 h  | Asha 24 h    |[Edit]|
|    | Frontend            | Level 3+     |                 |       |              |     |
| T2 | Payments API        | C#           | T1 Login form   | 60 h  | Ben 30 h     |[Edit]|
|    | Backend   [Split]   | Level 4+     |                 |       | Chen 30 h    |     |
| T3 | Data migration      | SQL          | T2 Payments API | 40 h  | (!) Unassigned|[Edit]|
|    |                     | Level 3+     |                 |       |              |     |
|    | Data                |              |            |       | No qualified |     |
|    |                     |              |            |       | person in the|     |
|    |                     |              |            |       | pool         |     |
|----------------------------------------------------------------------------------|
| h4 People and utilisation  (list, one stacked entry per member, every width)     |
| Asha                                                                             |
| Weekly 40 h  Leave 0 h  Available 256 h  Assigned 200 h of 256 h  78.1%          |
| [=======-----] (bar, named "Asha utilisation")                                   |
+----------------------------------------------------------------------------------+
```

Edit mode on a row (one row at a time; the Hours cell is replaced):

```
| T1 | Login form | Angular, Level 3+ | None | Hours [ 24 ] h  [Save] [Cancel] | ... |
|    |            |             |      | Enter hours above 0, up to 400. |     |
|    |            |             |      | (error text under the field)    |     |
```

**Regions** (reading order): plan heading and version, with the **Start new run** button at the end of the heading row; meta line "Created {createdAt}", followed by " · Based on version {basedOnVersionNumber}." only when `basedOnVersionNumber` is not null (null for version 1); change line; totals and the unassigned notice; alert area; task table; people and utilisation. The summary shows the API's `totals` and `number` as given.

**Start new run (Day 5a)**: a secondary `rmButton` (not the primary style; the plan is the page's main content) in the heading row of `plan-summary`, right-aligned at 600 px and wider; below 600 px it sits under the heading, full width. Label **Start new run**, busy **Starting…**. It reuses the same `startNewRun()` store call and `POST planning-runs` as Start planning and the older-run panels (§5.2, §5.6, §5.7), with the §4 `404`, `409`, `422` and network errors and copy. It starts a new run on the project's documents; the plan shown stays unchanged until the new run reaches Plan ready. Hint text under the heading row, always visible: "A new run analyses your documents again." While a plan reload is in flight (see Loading) the button is `aria-disabled`. On `202` the store reconnects SSE, the panel moves to 5.3 and focus moves to the run panel heading (`h3`, `tabindex="-1"`). On an error focus stays on the button; the alert is `role="alert"`, in the alert area, and described by the button (`aria-describedby`). On `409` the panel reloads `GET /latest` and focus moves to the run panel heading (the active run is shown).

**Task row shows**: `taskId`; `title`; `layer`; `skillName` with "Level {minimumProficiency}+" on its own line (e.g. "Level 3+"); "Depends on" one line per `dependsOn` entry as "{taskId} {title}", e.g. "T1 Login form", the title taken from `tasks[].title` of the same plan version (text "None" when empty; if an ID is not in `tasks`, the ID alone; display lookup only); `estimatedHours` as "{n} h", never rounded; assigned people: one line per `assignments` entry "{memberName} {hours} h" (`memberName` null shows "Former member"). A task with more than one assignment also shows the text chip "Split" (icon + text, same chip shape as §5.5). A task with `unassignedReason` shows a warning icon, the word **Unassigned** and the reason text; no button, no advice:

| `unassignedReason` | Text |
|---|---|
| `NoQualifiedMember` | No qualified person in the pool |
| `InsufficientCapacity` | Not enough available hours |

**People row shows**: `memberName` ("Former member" if null), "Weekly {weeklyCapacity} h", "Leave {leaveHours} h", "Available {availableHours} h", "Assigned {assignedHours} of {availableHours} h", "{utilisationPercent}%" as text, and a bar (existing `rm-progress-bar`, value `assignedHours`, max `availableHours`, accessible name "{memberName} utilisation"). With `availableHours` 0 there is no bar and the text "No available hours". The UI adds no overload colour or rule: it shows what the API returns.

**Components**: see §5.1 (`plan-summary`, `task-breakdown`, `utilisation-summary`). The page (`project-detail-page`) holds `plan.store` (version, load state, `editingTaskId`, saving, field error, alert) and calls `loadLatest()`, `changeEstimate(taskId, hours)`. Reused: `rm-error-state`, `rm-loading-state`, `rm-empty-state`, `rm-status-message`, inline alert, data table, form field, `rm-progress-bar`, `rmButton`. No new colour token.

| State | When | What is shown |
|---|---|---|
| Loading | `GET latest` in flight (first load) | loading state "Loading the plan…" |
| Reloading | `GET latest` in flight after a conflict | the previous plan stays at full strength (no reduced opacity, no overlay); a text cue "Updating the plan…" appears next to the plan heading; the plan region has `aria-busy="true"`; Edit and Start new run buttons are `aria-disabled`. The cue is not announced (the result is: "Plan version {number} loaded.") |
| Error | §4 | "Could not load the plan" + Try again |
| Empty tasks | `tasks` is empty | `rm-empty-state` "This plan has no tasks." + hint "Use Start new run above." (the button in the plan heading row; not expected; guards the table) |
| Empty people | `members` is empty | "No people in the resource pool." + "Add people to the resource pool, then use Start new run." (the button in the plan heading row; tasks show Unassigned) |
| Populated | version loaded | wireframe |
| Editing | a row's Edit pressed | Hours cell becomes a text field (`inputmode="decimal"`) prefilled with `estimatedHours`, Save and Cancel; other Edit buttons stay active (opening one closes the first, discarding its draft) |
| Saving | `POST estimate-changes` in flight | field and Cancel `aria-disabled`, Save busy "Saving…"; table not replaced yet |
| Validation error (client) | the typed value is not a plain decimal: digits with an optional decimal point, no sign, no exponent (including empty) | no request; "Enter a number of hours." under the field, field `aria-invalid="true"`, editor open, focus back in the field |
| Validation error (400) | `Plans.EstimateOutOfRange` or any other 400 | the message under the field (`errors.estimatedHours[0]`, else `detail`, else "Enter a valid number of hours."), field `aria-invalid="true"`, editor open, focus back in the field |
| Conflict (409) | `Plans.VersionStale` | alert in the alert area, latest version loaded, editor closed |
| Not found (404) | `Plans.VersionNotFound`: as 409. `Projects.ProjectNotFound` (project gone; any other 404 is treated the same): alert "This project no longer exists. Your change was not saved." + Back to projects, editor closed | §4 |
| Starting new run | Start new run pressed, `POST` in flight | button busy "Starting…", `aria-disabled`; errors per §4 |
| Saved (201) | new version returned | table, totals, people and heading replaced by the new version; change line shown; announced |
| Read-only (run in progress) | the latest run's `status` is `Running` (not `AwaitingBlueprintReview`, `Failed`, `PlanReady`) | the plan stays visible with the note below; every edit entry is unavailable or hidden; reading, compare and export stay |
| Conflict (409) `Plans.RunInProgress` | an edit was sent from a stale tab while a run is `Running` | the API message in the alert area ("A new planning run is in progress. Edit the plan after it ends."), the editor or dialog closes, the run is re-read and the note appears |

**Plan while a run is in progress (gate 1)**: above the plan heading a status note
(a status note: `info` icon plus text, `role="status"`): "A new planning run is in progress. This plan is read-only until it ends." Show it only while `PlanningRun.status` is `Running`. Edit buttons in the task table (Edit estimate, Pin, Change pin, Unpin), Apply on suggestions and what-if changes, and Restore version are `aria-disabled` (focusable, described by the note via `aria-describedby`) where they are the main control, and hidden where they are row actions inside a list that stays readable; the shown or hidden choice is the same at every width. Any open editor or dialog is closed and its draft discarded when the run starts. **Start new run** is unavailable too (a run is already active). When the run finishes, fails or waits for blueprint review, the note disappears, the controls work again and the live region says "The plan can be edited again." The API refuses edits with `409 Plans.RunInProgress` (`ProblemDetails.detail` as above); the UI does not rely on hiding alone.

**Interactions**:
- Edit on a row → editor opens in that row, field focused and its text selected → `editStarted(taskId)`.
- Save (or Enter in the field) → `estimateSaved({ taskId, estimatedHours })` → page `changeEstimate` → `201` → the new version replaces the old. The API recalculates assignments, so rows can change; the UI never recalculates.
- Cancel (or Escape) → editor closes, value discarded, no request.
- The hours field is a text field with `inputmode="decimal"` (a decimal keypad on touch devices; no spinner, no browser step rounding); the "up to {policy.maxTaskHours}" hint is text only. **Client validation checks one thing only: that the typed value is a plain decimal number (digits with an optional decimal point; no sign, no exponent).** Anything else, including an empty field, sends no request and shows "Enter a number of hours." under the field. All other rules (positive, the maximum, two-decimal precision) are **not** checked in the UI; they come from the API's 400 message (`detail`, or `errors.estimatedHours[0]`), shown verbatim under the field; if a 400 carries neither, the field shows "Enter a valid number of hours." Nothing is rounded in the UI.
- A client parse error and an API 400 are handled the same way: message under the field, `aria-invalid="true"`, field `aria-describedby` set to the hint and the message, focus returns to the hours field (see Keyboard and focus).
- Unchanged value: Save is still sent; the API answers (no client rule).
- Start new run → `startNewRequested` → page `startNewRun()` (§5.8 Start new run).

**Keyboard and focus**: Tab order: plan heading (not a tab stop) → **Start new run** → table (Edit buttons, one per row, in row order) → (in edit mode: field → Save → Cancel) → people list (no controls). In the card layout (below 960 px) the order is the same, card by card. Each Edit button has an accessible name "Edit estimate for {taskId} {title}"; Save "Save estimate for {taskId}"; Cancel "Cancel editing {taskId}". The hours field has a visible label "Hours" tied to the row (`aria-label` "Estimated hours for {taskId} {title}") and `aria-describedby` that always includes the hint and, when present, the error message element (so a screen reader reads the message when the field gets focus). Enter saves, Escape cancels (ignored while saving). Focus after: Edit pressed → hours field; Cancel/Escape → that row's Edit button; 201 → that task's Edit button in the new table (matched by `taskId`); **client parse error or API 400 → focus returns to the hours field** (from Save or Enter; the field is re-enabled first after a 400), where the message is read through `aria-describedby`; 409 and `UnknownTask` → the alert is `role="alert"`, and once the reload succeeds focus moves to the plan heading (`h3`, `tabindex="-1"`) so the user reads the alert first, then to Tab on; **if the reload after a 409 fails, focus moves to the error state** ("Could not load the plan", its heading `tabindex="-1"`) so Try again is next in Tab order; 404 other than `VersionNotFound` → focus moves to the **Back to projects** link in the alert; network error → stays on Save. **Arrival at Plan ready**: when the run reaches `PlanReady` during the visit (SSE event), focus moves to the `h3` "Plan version 1" only if focus is on the page body or inside the Planning section; if the user is elsewhere (for example in the Add requirements form) focus is not moved and the polite announcement alone tells them. On initial page load focus is not moved. Approve → run panel heading is unchanged (§5.4). Live region (polite, persistent `role="status"`): "Estimate saved. Now plan version {number}. Assignments were recalculated." and "Plan version {number} loaded." after a conflict reload. Field errors are linked and not announced twice. Sticky headers or the dialog-free editor never obscure the focused field (scroll margin on rows).

**Responsive**: from 960 px up: the table as drawn. **Below 960 px (medium and narrow): the card layout**; there is no merged-column table. Each task is a card (label: value pairs, `dl`) in one column, with the editor inside the card; no sideways scroll at 320 px (no table that needs horizontal scrolling). Below 960 px the table's header row is visually hidden but kept for assistive technology, and every value keeps its label. From 600 to 959 px Edit keeps its natural width and Save and Cancel sit side by side; below 600 px Edit is full width, Save and Cancel are equal width, **Start new run** is full width under the heading. The people list is stacked at every width: per member the name, then the hours and `utilisationPercent` line, then the bar on its own line (the one-line row from 600 px was dropped after the Day 5a UX review; accepted).

**Copy**: heading "Plan version {number}"; "Created {createdAt}"; "Based on version {basedOnVersionNumber}." (not for version 1); skill level "Level {minimumProficiency}+"; change line "Changed the estimate of "{title}" from {fromHours} h to {toHours} h."; totals "Estimated {estimatedHours} h", "Assigned {assignedHours} h", "Unassigned {unassignedHours} h ({unassignedTaskCount} tasks)"; notice "{unassignedTaskCount} tasks are unassigned. See the table." (singular "1 task is unassigned."); "Unassigned" with the reason text; "Split"; "Former member"; buttons **Edit**, **Save**, **Cancel**, busy **Saving…**; field hint "Enter hours above 0, up to {policy.maxTaskHours}."; conflict "The plan changed while you were editing. Your change was not saved. The latest version is shown."; save error "Could not save the estimate. Your value is still here. Try again."; section headings "Tasks" and "People and utilisation"; leave "Leave 0 h"; button **Start new run** (busy **Starting…**) with the hint "A new run analyses your documents again."; reload cue "Updating the plan…"; client error "Enter a number of hours."; 400 fallback (no field message, no `detail`) "Enter a valid number of hours."; project gone on save "This project no longer exists. Your change was not saved." with the link "Back to projects"; empty-tasks hint "Use Start new run above."; empty-people text "No people in the resource pool." + "Add people to the resource pool, then use Start new run." (the plan states in the Empty rows above use these strings).

#### 5.8 Day 5b addendum: Resource Matcher explanations, suggestions and pins

Day 5b replaces the "Out of scope: Resource Matcher" sentence above; everything else in §5.8 stays. The commentary panel sits between the alert area and **Tasks**, full width at every width.

```
| [alert area]                                                                     |
| h4 Explanations and suggestions                                                  |
|   (spinner) Explanations are being written…            (loading; plan usable)    |
|   h5 Suggestions                                                                 |
|   +----------------------------------------------------------------------------+ |
|   | (check) Checked: fits capacity and skills                                  | |
|   | Move T2 Payments API to Ben.                       (one line per pin)      | |
|   | Asha 200 h → 176 h · Ben 120 h → 144 h             (hoursChanges)          | |
|   | Assigns T5 Reporting, unassigned now.              (newlyAssignedTaskIds)  | |
|   | "{reason}"  (Resource Matcher's words)                                     | |
|   | Applying pins these tasks to these people.              [Apply suggestion] | |
|   +----------------------------------------------------------------------------+ |
|   h5 Why each task went where                                                    |
|   T1 Login form → Asha: {text}                                                   |
|   T3 Data migration → Unassigned: {text}                                         |
|   > Suggestions that did not fit (2)        (details/summary, collapsed)         |
|     Move T4 Search to Chen. Not used: Another task would become unassigned.     |
| h4 Tasks ... Assigned to column, pinned row:                                     |
| T2 | Payments API | ... | Ben 60 h  [pin] Pinned to Ben  | [Edit] [Change pin] [Unpin] |
| T6 | Audit log    | ... | (!) Unassigned [pin] Pinned to Chen,  | [Edit] [Change pin] [Unpin] |
|    |              |     | who does not have the skill at this level           |
```

**Commentary states** (`CommentaryViewState`; the plan, pins and estimates work in every state):

| State | When | What is shown |
|---|---|---|
| Loading | `commentary.status` is `NotRequested`; the store calls `POST commentary` once per version, the first time that version is shown | `rm-loading-state` inline "Explanations are being written…"; no skeleton over the plan |
| Ready | `200`, `status` `Ready` | suggestions, explanations, the collapsed rejected list |
| Ready, no suggestions | `suggestions` empty | "No changes suggested for this version." in place of the suggestion list |
| Unavailable | `503` or network (§4) | a warning icon (`rm-icon`, `--color-status-warning`) + text in `--color-text`, inside the panel (not `role="alert"`; `rm-status-message` has no warning look, so no new variant is added): "Explanations unavailable." + the §4 sentence for the `code`; **Try again** except for `CommentaryLlmNotConfigured` |
| Retrying | Try again pressed | button busy "Trying again…", the message stays |

A response for a version that is no longer on screen is dropped by the store. After Apply, a pin or an estimate edit the new version starts at Loading.

**Suggestion item** (one per `suggestions[]` entry, API order; a list item with a divider, not a card in a card): status line with the success check icon + "Checked: fits capacity and skills" (`--color-success`, text carries it); one line per `pins[]` entry "Move {taskId} {title} to {memberName}." (title looked up from `tasks[]`; null name "Former member"); hours line per `hoursChanges[]` "{memberName} {fromHours} h → {toHours} h" (shown as given; arrow has the text alternative "to"); "Assigns {taskId} {title}, unassigned now." per `newlyAssignedTaskIds` entry; the `reason` as a quote labelled "Resource Matcher:"; the note "Applying pins these tasks to these people."; secondary `rmButton` **Apply suggestion**, accessible name "Apply suggestion {suggestionId}: {first pin line}". Busy: that button "Applying…", `aria-busy`; every other Apply, Pin, Change pin, Unpin, Edit and Start new run is `aria-disabled` while any change is in flight (`changeBusy`).

**Explanations**: `explanations[]` in API order, a `ul`: "{taskId} {title} → {memberName}: {text}"; `memberId` null shows "Unassigned" instead of a name. Text is shown verbatim, never parsed.

**Rejected list**: native `details`/`summary` "Suggestions that did not fit ({rejected.length})", closed by default, hidden when empty. Each entry: the pin lines as above (an unknown task shows its ID only; an unknown person "Unknown person"), then "Not used: {reason text}" with the info icon. No Apply. Reason text per `rejectionReason`:

| `rejectionReason` | Text |
|---|---|
| `UnknownTask` | Names a task that is not in this plan. |
| `UnknownMember` | Names a person who is not in the resource pool. |
| `MemberNotQualified` | The person does not have the skill at the required level. |
| `ExceedsAvailableHours` | The person does not have enough available hours. |
| `WouldUnassignOtherTask` | Another task would become unassigned. |
| `ConflictsWithUserPin` | It would move a task you pinned. |
| `NoChange` | It would not change any assignment. |

**Pins on task rows and cards**: a pinned task shows the pin icon + "Pinned to {pinnedMemberName}" ("Former member" if null) in the Assigned to cell, same chip shape as §5.5, neutral `--color-text-muted` border and `--color-text` text (no new token). The actions cell holds **Edit**, then **Pin** (unpinned) or **Change pin** and **Unpin** (pinned); all secondary `rmButton`, at least 24 by 24 px. Pin and Change pin open `pin-task-dialog`: title "Pin {taskId} {title}", `rm-select-field` "Person" listing `members[]` by `memberName` (current pin preselected), hint "The whole task goes to this person. If they lack the skill or hours, the task stays unassigned and says why.", buttons **Pin task** (busy "Pinning…") and **Cancel**. Unpin sends at once (no dialog; reversible by pinning again). Pin reasons, shown after the warning icon and **Unassigned** as in 5a:

| `unassignedReason` | Text |
|---|---|
| `PinnedMemberNotQualified` | Pinned to {pinnedMemberName}, who does not have the skill at this level |
| `PinnedMemberOverCapacity` | Pinned to {pinnedMemberName}, who does not have enough available hours |

**Change line** (Day 5b versions, in `plan-summary` where the 5a estimate line sits; one line per `pinChanges` entry): from null "Pinned "{title}" to {toMemberName}."; to null "Removed the pin from "{title}"."; both set "Moved the pin of "{title}" to {toMemberName}." When `appliedSuggestionId` is set the lines are preceded by "Applied suggestion {appliedSuggestionId}."

**Interactions**: Apply → `applyRequested(id)` → page `applySuggestion(id)` → `POST suggestions/{id}/apply` → `201` replaces the plan (as the 5a Saved state), then commentary Loading. Pin → dialog → Pin task → `pinSaved` → page `changePin(taskId, memberId)` → `201`. Unpin → `unpinRequested` → `changePin(taskId, null)`. Errors per §4.

**Keyboard and focus**: Tab order inside the plan: Start new run → Try again (Unavailable only) → each suggestion's Apply → rejected `summary` (Enter/Space toggles) → task table (per row: Edit, Pin or Change pin, Unpin) → people. Accessible names: "Pin {taskId} {title}", "Change pin for {taskId} {title}", "Unpin {taskId} {title}". Dialog: initial focus the Person select; Escape or Cancel closes and returns focus to the button that opened it; a 400 or network error keeps the dialog open, focus on the select with the message linked by `aria-describedby`. After `201`: Apply → focus to the plan heading `h3` (the whole plan changed); pin or unpin → that task's first pin button in the new table (Change pin after pinning, Pin after unpinning), matched by `taskId`. `409`/`404` → as 5a (alert, reload, focus to the plan heading; error state if the reload fails). Polite live region (the existing `role="status"`): "Explanations ready. {suggestions.length} suggestions." or "No changes suggested."; "Explanations unavailable."; "Suggestion {id} applied. Now plan version {number}. Assignments were recalculated."; "{taskId} pinned to {name}. Now plan version {number}."; "Pin removed from {taskId}. Now plan version {number}." The Loading text is not announced.

**Responsive**: suggestions, explanations and the rejected list are one column at every width. From 960 px Apply sits right-aligned on the note's line; below 960 px the pin badge and the Edit, Pin, Change pin, Unpin buttons sit in the task card's actions row (wrapping); below 600 px Apply and the card's buttons are full width, stacked. No sideways scroll at 320 px; long names and reasons wrap.

### 5.7 Failed run

```
+------------------------------------------------------------+
| h2 Planning                                                |
| h3 (!) Planning failed                                     |
| {failure.message}                                          |
| [Retry]                  (canRetry)                        |
| --- or, when not resumable ---                             |
| This run cannot be resumed. Start a new run.               |
| [Start new run]                                            |
+------------------------------------------------------------+
```

The error icon and heading carry the failure; `--color-danger` repeats it. Retry shows only when `canRetry` is true and `failure.code` is not `CheckpointNotResumable`; otherwise the not-resumable text and **Start new run** show. Retry busy "Retrying…" → `202` → panel returns to 5.3, SSE reconnects. Start new run → `POST planning-runs` (same as Start planning).

**Keyboard and focus**: the failure panel has `role="alert"` (failure is announced once on arrival); focus does not move on arrival. Tab: Retry or Start new run. After Retry or Start new run succeeds: focus to the run panel heading. On error: focus stays on the button; the inline error per §4 is `role="alert"` and described by the button (`aria-describedby`).
**Copy**: heading "Planning failed"; buttons **Retry**, **Start new run**; busy "Retrying…".

## 6. Acceptance checklist

- [ ] Planning section: Loading, Error, Empty (and no-ready-documents hint) render with the §5.2 copy.
- [ ] Run panel: Analysing shows "{chunksAnalysed} of {chunkTotal} parts" and a named progress bar; DesigningBlueprint shows text only; Reconnecting and Lost show the specified copy; Refresh status works.
- [ ] Run panel: only the listed moments are announced (polite `role="status"`), never chunk counts.
- [ ] Review: choices render in API order; each shows layer, technology, origin chip text, skill, holder count, rationale and evidence with document name and location; Potential gap badge only when `potentialGap`.
- [ ] Review: a swap needs both fields, one per layer; a Mandated swap opens the confirm dialog (initial focus Cancel) and only then is added; pending swaps show "Holder count and gap are known after you approve."
- [ ] Review: Approve sends the swaps; each 400 and 409 in §4 shows its message and a way forward; no dead end.
- [ ] Older approved run (5.6): read-only list, "replaces {technology} ({origin})", the note "This run was approved before task planning was available. Start a new run to get tasks.", Start new run works, no task breakdown action.
- [ ] Day 5a run panel: DecomposingTasks and AllocatingCapacity show the specified rows (text only, no bar) and announce the specified polite messages once; the approve flow continues to the plan without stopping at "Blueprint approved".
- [ ] Day 5a plan view: Loading, Reloading (after an estimate conflict only), Error, Empty tasks, Empty people, Populated, Editing, Saving, client error, 400, 404 (both kinds), 409 each render with the §5.8 copy.
- [ ] Day 5a plan view: a secondary **Start new run** button sits in the plan heading row, is first in Tab order, reuses `startNewRun()` with the §4 start errors, keeps focus on the button on error, and moves focus to the run panel heading on `202`.
- [ ] Day 5a plan view: during a reload the plan is not dimmed (no opacity rule); the text cue "Updating the plan…" and `aria-busy` are present.
- [ ] Day 5a task table: "Depends on" shows "{taskId} {title}" per entry (e.g. "T1 Login form"), looked up from the same plan's tasks.
- [ ] Day 5a plan view: version number, "Based on version {n}." (only when `basedOnVersionNumber` is set), skill "Level {n}+", change line, totals, per-person available, assigned, leave and `utilisationPercent` are shown as the API returns them; no hours, percentage, split decision or overload is computed in components (counting `assignments` entries for the "Split" chip is the only derivation).
- [ ] Day 5a task table: unassigned tasks show the icon, the word "Unassigned" and the reason text, with no recommendation or action; split tasks show every person with hours and the "Split" text chip; `memberName` null shows "Former member".
- [ ] Day 5a estimate edit: Edit, Save, Cancel and Enter/Escape work from the keyboard; focus goes to the field on open, to the same row's Edit button after Save or Cancel, returns to the field on a client parse error or a 400, goes to the plan heading on 409 (to the error state if the reload fails) and to the Back to projects link on a project-gone 404; the client checks only that the value parses as a number ("Enter a number of hours."); the message (client or 400) is under the field, linked with `aria-describedby`, `aria-invalid` set.
- [ ] Day 5a focus on arrival: after a successful Approve focus is on the run panel heading; if the run reads back as something other than Running, focus is on the heading of the view that renders (approved blueprint summary, blueprint review, plan summary, or error state); if no view renders (empty, or run dismissed), no focus move is pending and a later render never takes focus; at Plan ready focus moves to the plan heading only if it was on the body or inside the Planning section.
- [ ] Day 5a estimate edit: the saved version and conflict reload are announced in the polite region; the 409 and network alerts are `role="alert"`.
- [ ] Day 5a plan view: unassigned and error status shown by text or icon as well as colour; each person's bar has an accessible name and text values beside it; targets at least 24 by 24 px.
- [ ] Day 5a plan view: templates and SCSS give the table from 960 px up and stacked cards below 960 px (no merged-column table), no sideways scroll at 320 px. Judged by `ux-review` from the code.
- [ ] Day 5b commentary: Loading, Ready, Ready with no suggestions, Unavailable (each `code` and network, Try again except `CommentaryLlmNotConfigured`) and Retrying render with the §5.8 addendum copy; the tasks, pins and utilisation stay shown and usable in every state; `POST commentary` is sent once per version shown.
- [ ] Day 5b suggestions: each shows the check icon and "Checked: fits capacity and skills", the pin lines, hours changes and newly assigned tasks as the API gives them, the reason and Apply; Apply busy, `201`, `409`, both `404`s, project-gone and network render the §4 copy; success and reload are announced.
- [ ] Day 5b rejected list: closed `details` with the count, hidden when empty, each entry with "Not used:" and the reason text from the table; no Apply.
- [ ] Day 5b pins: pinned rows and cards show the icon and "Pinned to {name}"; Pin, Change pin and Unpin have the specified accessible names; the dialog opens on the Person select, Escape returns focus to the opener; after `201` focus is on the task's pin button (pin, unpin) or the plan heading (apply); the two pin reasons show the icon, "Unassigned" and their text.
- [ ] Day 5b: while an apply or pin is in flight, every other change button is `aria-disabled`; no hours, fit or qualification is computed in components (counting `suggestions` and `rejected` entries is the only derivation).
- [ ] Day 5b: templates and SCSS give one-column commentary at every width, the pin controls in the card actions row below 960 px, full-width buttons below 600 px, no sideways scroll at 320 px. Judged by `ux-review` from the code.
- [ ] Gate 1 read-only plan: while `status` is `Running` the note "A new planning run is in progress. This plan is read-only until it ends." shows, every edit entry (estimate, pin, apply suggestion, apply what-if, restore version) and Start new run is unavailable (`aria-disabled`, described by the note) or hidden; with `AwaitingBlueprintReview`, `Failed` or `PlanReady` the note is absent and editing works; a 409 `Plans.RunInProgress` shows the API message in the alert area.
- [ ] Gate 1 no auto-navigation: when the blueprint is ready the user stays on step 1; the live region says "The blueprint is ready for review." and the link "Review the blueprint" is in the action bar.
- [ ] Failed: `failure.message` shown; Retry only when `canRetry`; otherwise "This run cannot be resumed. Start a new run." and Start new run; Retry 409s handled.
- [ ] Origin, gap and failure are shown by text or icon as well as colour; chips meet 4.5:1 text, 3:1 icon.
- [ ] Every control is reachable and operable with the keyboard; focus after dialogs, Approve, Retry and Start is as specified; focus is visible and not obscured; targets at least 24 by 24 px.
- [ ] No percentage, holder count, gap, origin or retry decision is computed in components; all come from the API fields named above.
- [ ] Templates and SCSS implement stacked layout at narrow (< 600 px), no sideways scroll at 320 px. Judged by `ux-review` from the code.

## 7. Open questions and contract gaps

1. **Resolved, stage after a decision**: the API now has stage `ApplyingDecision`. The run panel shows the heading "Applying your decision…" for it, also after a page reload.
2. **Gap, ready-documents check**: the start button hint uses document `status` already loaded on the page; the API's `422` stays the authority.
3. **Gap, progress bar**: the bar needs value and max (`chunksAnalysed`, `chunkTotal`); the shared bar takes 0 to 100. Frontend-dev adds a `max` input, or the UI passes the two numbers (no formula in the design).
4. **Decided by the user: approve only, no reject.** The user can swap and approve, or start a new run. The legacy (Completed) run panel heading is "Older run". The Start planning error is linked to the button with `aria-describedby`.
5. **Mandated confirmation**: designed as the confirm dialog only (`mandatedSwapConfirmed` true after it). Confirm.
6. **Plan Open 1/2** (new run while paused; pending count after approval): designed per the recommended answers (yes; pending text).
7. **Day 5a decisions (approved at Gate 1; Start new run on the plan view and the 960 px card breakpoint approved by the user)**: each estimate edit creates a new plan version and the current number is shown (plan Open 3); leave is 0 h for now and shown as "Leave 0 h" (Open 1); runs approved before Day 5a are not continued, the user starts a new run (Open 2).
8. **Day 5a contract gaps** (the plan is not edited):
   - `utilisationPercent` when `availableHours` is 0 (null, 0 or missing?). The design shows "No available hours" and omits the bar and percentage; the contract should say which value.
   - No explicit "split" flag on a task. The design shows the "Split" chip when `assignments` has more than one entry. Add `isSplit` if the team prefers the API to decide.
   - Resolved: `basedOnVersionNumber` is in the contract; the plan heading shows "Based on version {n}." (null for version 1, then hidden).
   - `409 Plans.VersionStale` and `404` carry no latest version; the UI reloads `GET latest` after them (assumed).
   - `PlanReady` run response has no `versionId` or `number`; the UI loads `latest`. Fine if intended.
   - Resolved: dependency labels show the ID plus the title of that task from the same plan's `tasks` (no contract change).
   - Existing Day 4 gap 3 (bar max) also applies to the utilisation bar (`assignedHours`, `availableHours`).
   - Version history and "reject" are not in the contract; not designed.
9. **Out of scope**: Resource Matcher explanations and suggestions (Day 5b), dashboard (Day 6), leave entry (Day 7).
10. **Tokens for frontend-dev**: define `--color-tag-mandated`, `--color-tag-preferred`, `--color-tag-pool-aligned`, `--color-tag-recommended`, `--color-status-gap` in `styles.scss` as aliases listed in §5.5 (no new hex; contrast inherited). New shared components: `origin-tag`, `potential-gap-badge`.
11. **Day 5b decisions (user, final)**: commentary runs automatically once per version on first view; pins are whole-task only and suggestions never split; pinning to an unqualified person is allowed and shown with its reason; rejected suggestions are listed collapsed with their reason. No new token or shared component; `pin-task-dialog` and `allocation-commentary` are feature components.
12. **Day 5b contract gaps** (the plan is not edited):
    - `pinChanges[]` has `toMemberName` but no `fromMemberName`; the change line avoids the old name. Add it if "Moved the pin from Asha to Ben" is wanted.
    - `rejected[].pins` is written `[ … ]`: assumed the same shape as `suggestions[].pins` with `memberName` null for an unknown person.
    - Changing an existing pin is assumed to be one `POST pin-changes` with the new `memberId` (no unpin first). Confirm.
    - The 503 `code` must reach the client as a ProblemDetails extension so the UI can pick the copy; `CommentaryLlmNotConfigured` hides Try again.
    - `members[]` may hold `memberName` null (deleted person); the picker shows "Former member". Should such people be pinnable, or omitted by the API?
    - No `qualifiedMemberIds`: the picker does not mark qualified people (decision 3 accepted that).
