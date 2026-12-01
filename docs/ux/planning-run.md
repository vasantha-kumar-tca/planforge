# UX spec: Planning run (start, live progress, blueprint review, retry)

- **Status**: Reviewed (ux-review APPROVE)
- **Plan**: backlog 4c, [day4-architect-checkpoint.md](../plans/day4-architect-checkpoint.md) §1, §3.2 (HTTP, SSE, Angular), §4 (statuses, failure and retry). The start route and `PlanningRunResponse` also come from [day4-workflow-analyst.md](../plans/day4-workflow-analyst.md) §3.
- **Module**: Guided Planning Wizard, checkpoint 1 (tech blueprint review). Sits on the project detail page of [projects.md](projects.md) §5.2.
- **Design system**: [design-system.md](design-system.md). Reused: Panel, Button, Processing status, Progress bar, Dialog, Confirm dialog, Status message, Inline alert, Empty/loading/error states, Skill chip, Form field. New: *Origin tag chip* and *Potential gap badge* (outline existed; now detailed in §5.5), *Run panel*. No new colour value (see §7).

## 1. Users and jobs

- **User role**: delivery manager / architect (from the backlog item).
- "When my requirements documents are ready, I want to start planning, so ReqMapper proposes a technology per layer."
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
    ByStatus -- BlueprintApproved --> Approved["Blueprint approved (read-only)"]
    ByStatus -- Failed --> Failed["Failed: message"]
    ByStatus -- Completed --> Legacy["Older run: Start new run"]
    Running -- "SSE lost" --> Stale["Stale: Reconnecting, then Refresh status"]
    Stale -- "back / Refresh" --> Running
    Running -- "event AwaitingBlueprintReview" --> Review{{"Checkpoint 1: review blueprint"}}
    Running -- "event Failed" --> Failed
    Review -- "swap (Mandated needs confirm dialog)" --> Review
    Review -- "Approve blueprint: 202" --> Applying["Running: applying decision (SSE reconnect)"]
    Review -- "400 / 409" --> Review
    Applying -- "BlueprintApproved" --> Approved
    Applying -- "Failed" --> Failed
    Failed -- "canRetry: Retry 202" --> Running
    Failed -- "not resumable: Start new run" --> Running
    Approved --> Exit["Exit: task breakdown comes next (Day 5, not available yet)"]
```

Checkpoint 1: the user reviews the proposed blueprint and may swap choices; approving ends the run as *Blueprint approved*. No rejection action exists in v1 (the contract is approval only; see §7). The run is a background job: the user may leave the page and return; `GET /latest` restores the state and, if Running, the stream reopens. A paused run (awaiting review) waits indefinitely and survives an API restart.

## 3. Screen map

| Screen | Route | Page component | Purpose |
|---|---|---|---|
| Planning section of project detail | `/projects/:projectId` (existing, `features/projects/projects.routes.ts`) | `pages/project-detail-page/` (existing smart page; provides `planning-run.store`) | start, watch, review, approve, retry |

No new route. The section shows one of five **states of the run**, each a presentational component under `features/projects/components/`: `planning-start-panel` (empty), `planning-run-panel` (Running, stale, failed), `blueprint-review` (awaiting review), `blueprint-summary` (approved, read-only), plus the swap dialog. Titles and the dialogs stay as in projects.md.

## 4. Errors and recovery

API messages are shown verbatim from ProblemDetails `detail` (ProblemDetails `errors.<key>[0]` for 400 validation); codes are never shown.

| Situation | What the user sees | What they can do |
|---|---|---|
| `GET /latest` network or 5xx | Error state "Could not load planning" + "The ReqMapper API did not respond. Check that it is running, then try again." | **Try again** |
| `GET /latest` 404 `Planning.NoRunYet` | Not an error: the empty state | **Start planning** |
| Start `404` (project gone) | Inline alert "This project no longer exists." | Back to projects |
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

## 5. Screens

### 5.1 Planning section, layout (inside `/projects/:projectId`, `pages/project-detail-page/`)

The section is a full-width **Planning** panel placed after the project header and status region, **before** the Documents/Add requirements grid, so the main next step is first. Documents stay first inside the grid as in projects.md; only the Planning panel is new above them. Tab order: ... Back, Edit, **Planning controls**, then documents.

```
+----------------------------------------------------------------------------------+
| h2 Planning                                                                      |
| [state area: one of 5.2 / 5.3 / 5.4 / 5.6 / 5.7]                                 |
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
| `blueprint-summary` | presentational | choices (`TechChoice[]`), `approvedAt` | none |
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
| ReqMapper reads your ready documents and proposes a        |
| technology per layer. You review it before anything else.  |
| [Start planning]    (disabled-looking text: see below)     |
+------------------------------------------------------------+
```

| State | When | What is shown |
|---|---|---|
| Loading | `GET /latest` in flight | loading state "Loading planning…" (label in the page status region) |
| Error | request failed | error state, §4 |
| Empty | `404 Planning.NoRunYet` | the panel above |
| Empty, no ready documents | no document row on the page has `status` Ready | button stays active (the API decides, `422`); hint under it "Planning needs at least one ready document. Add requirements below." |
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
| Live | stream open | "Live updates on." |
| Reconnecting | stream dropped, retrying | last stage kept; line "Reconnecting…" (text, no alert, nothing announced) |
| Lost | 3 failed reconnects | "Live progress lost. The run may still be going." + **Refresh status** |

**Interactions**: leaving the page does not stop the run. Refresh status → busy "Refreshing…" → `GET /{runId}` and a new stream.
**Keyboard and focus**: the only control is Refresh status (Tab). Focus never moves on stage changes. After Refresh, focus stays on the button; if it disappears (live again), focus moves to the panel heading.
**Announcements** (polite region, `role="status"`, persistent): "Analysing documents." once when the run starts; "Designing the technology blueprint." on the stage change; "The blueprint is ready for your review." when status becomes AwaitingBlueprintReview; "Live progress lost." on Lost. Chunk counts are never announced; the progress bar has an accessible name "Analysis progress" and exposes its value.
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

**Swap dialog** (`rm-dialog`, form size): title "Swap {layer} technology"; intro "Current choice: {technology} ({origin})."; fields **Technology** and **Skill name** (text fields, both required, hint "1 to 100 characters"; the character limits are checked by the API, the UI shows its message under the field and does not count); buttons Cancel, **Save swap**. Initial focus: Technology. If the current choice's origin is `Mandated`, the dialog shows a warning panel (icon + text): "{technology} is Mandated by your requirements. Swapping it goes against the document." with a checkbox **I confirm I want to replace this Mandated choice** (required before Save swap; `mandatedSwapConfirmed` is then sent true).

**Mandated confirm dialog** (`rm-confirm-dialog`): after Save swap on a Mandated choice, title "Replace Mandated technology {technology}?", text "Your requirements mandate {technology}. If you approve, the blueprint uses {new technology} instead, and this is recorded as a replaced Mandated choice.", buttons **Cancel** (initial focus) and **Replace Mandated choice** (danger). Without confirming, the swap is not added. The checkbox in the swap dialog is therefore not shown; the confirm dialog is the explicit confirmation (decision: one confirmation, the dialog; see §7).

| State | When | What is shown |
|---|---|---|
| Loading | `GET /blueprint` in flight | loading "Loading the blueprint…" |
| Error | request failed or 409 | §4 |
| Populated | `AwaitingBlueprintReview` | wireframe |
| Approving | `POST` in flight | Approve busy "Approving…", swap buttons inactive (`aria-disabled`) |
| Approve error | §4 | inline alert above the button, `role="alert"`, focus stays on Approve |
| No swaps | draft empty | count line hidden |

**Interactions**: Swap → dialog → Save swap → (Mandated: confirm dialog) → choice shows pending swap, count updates. Undo swap → choice returns to its proposed state. Approve blueprint → `POST blueprint-decision` with the swaps → `202` → panel shows 5.3 "Applying your decision…" and reopens SSE → status BlueprintApproved → 5.5.

**Keyboard and focus**: Tab: Approve blueprint → per choice: Evidence summary (if any), Swap/Edit/Undo. Evidence `<details>` toggles with Enter/Space. Dialog: focus trap, Escape cancels (ignored while busy). After Save swap or Cancel: focus returns to that choice's Swap/Edit button. After Undo swap: that choice's Swap button. After a failed Approve: focus stays on Approve. After a successful Approve: focus moves to the run panel heading. Announced politely: "Swap saved for {layer}.", "Swap undone for {layer}.", "{n} swaps pending." Not announced: evidence toggles.

**Responsive**: wide: two-line rows (technology and chips on line one; skill, holders, rationale on line two); narrow: stacked, buttons equal width, Approve full width. Chips wrap, never truncate.

**Copy**: heading "Review the technology blueprint"; intro "Check each choice. You can swap a technology before approving. Approving ends this run with an approved blueprint."; buttons **Approve blueprint**, **Swap {layer}**, **Edit swap**, **Undo swap**, **Save swap**; pending note "Holder count and gap are known after you approve."

### 5.5 Origin tag chip and Potential gap badge (shared patterns)

- **Origin tag chip**: a soft rectangle like the Skill chip (`--radius-sm`, `--color-surface-muted`, `--color-border`, `--font-size-xs`, min height 24 px) with an icon and the text. Text is `--color-text` (14.5:1 / 11.7:1 on the chip fill). Icon colour per origin, decorative, `aria-hidden`:

| Origin | Text | Icon | Icon token (alias, no new value) |
|---|---|---|---|
| Mandated | Mandated | lock | `--color-tag-mandated` = `--color-primary` |
| Preferred | Preferred | star | `--color-tag-preferred` = `--color-primary` |
| PoolAligned | Pool-Aligned | check | `--color-tag-pool-aligned` = `--color-success` |
| Recommended | Recommended | lightbulb | `--color-tag-recommended` = `--color-text-muted` |

- **Potential gap badge**: same shape, `--color-status-gap` (= `--color-status-warning`, 5.3:1 / 8.6:1 on `--color-surface`; 4.5:1 / 7.5:1 on `--color-surface-muted`), warning icon and the text "Potential gap" in `--color-text`. Shown only when the API's `potentialGap` is true. The tag text carries the meaning; colour only repeats it. Accessible text of the chip equals its visible text. Not focusable. Implementations: `shared/ui/origin-tag/`, `shared/ui/potential-gap-badge/`.

### 5.6 Blueprint approved (`status` BlueprintApproved)

```
+----------------------------------------------------------------------+
| h2 Planning                                                          |
| h3 Blueprint approved   (approved {approvedAt, d MMM y, HH:mm})      |
| (i) Task breakdown comes next. It is not available yet.              |
|----------------------------------------------------------------------|
| ul "Approved technology choices" (read-only, same rows as 5.4)       |
|  Hosting   AWS   [Pool-Aligned]  Skill: AWS  Pool holders: 1         |
|            replaces Azure App Service (Mandated)                     |
|  ...                                                                 |
+----------------------------------------------------------------------+
```

Same row layout as review, with no buttons. A replaced choice shows "replaces {replaces.technology} ({replaces.origin})" and, when `replaces.origin` is Mandated, the extra text "Mandated swap confirmed" when `mandatedSwapConfirmed` is true. Recalculated tag, holder count and gap are shown as the API returns them. No "Start task breakdown" button (do not fake it). A secondary **Start new run** is allowed (its `409`/`422` per §4).

| State | When | What is shown |
|---|---|---|
| Loading / Error | `GET /blueprint` | as 5.4 |
| Populated | BlueprintApproved | as drawn |

**Keyboard and focus**: Tab: Start new run → evidence summaries. On arrival from Applying, focus on the `h3` "Blueprint approved" (`tabindex="-1"`), announced politely: "Blueprint approved." **Copy**: "Task breakdown comes next. It is not available yet."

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
- [ ] Approved: read-only list, "replaces {technology} ({origin})", Day 5 note, no task breakdown action.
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
7. **Tokens for frontend-dev**: define `--color-tag-mandated`, `--color-tag-preferred`, `--color-tag-pool-aligned`, `--color-tag-recommended`, `--color-status-gap` in `styles.scss` as aliases listed in §5.5 (no new hex; contrast inherited). New shared components: `origin-tag`, `potential-gap-badge`.
