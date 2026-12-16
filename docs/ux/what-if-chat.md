# UX spec: Rebalance chat

> Shown to users as 'Rebalance' (renamed 2026-12-08).
- **Status**: Approved at gate 1 (2026-12-07), implemented
- **Plan**: Day 7b, Rebalance chat (FR-14); contract in
  [day7b-what-if-chat.md §3](../plans/day7b-what-if-chat.md#3-contracts); decision
  [ADR 0044](../adr/0044-what-if-changes-parsed-by-a-facade-checked-and-applied-in-csharp.md)
- **Module**: Rebalance chat (blueprint module 4), on the Plan tab (Checkpoint 2)

Every value on these screens comes from `WhatIfPreviewResponse` or `PlanVersionSummaryResponse`.
The UI does no arithmetic and decides no outcome: hours, statuses, reasons and `canApply` come from
the API.

## 1. Users and jobs

- User role: the delivery manager from the backlog item.
- Job: "When the team changes (leave, a new hire, someone leaving), I want to say it in one
  sentence, see exactly what will change and apply it as a new version, so I can rebalance the
  plan without a new planning run or editing the Resource Pool."

## 2. Journey

```mermaid
flowchart LR
    Tab["Plan tab, current version"] -- Rebalance --> D["Rebalance dialog"]
    D -- Send sentence --> P{{"Preview"}}
    P -- name matches two people --> Q["Question: which one?"]
    Q -- choose --> P
    P -- nothing usable / rejected --> D
    P -- Discard --> D
    P -- Apply --> V["Version N+1 saved; plan behind updates"]
    V -- Compare with version N --> C["Comparison (child dialog, 7a)"]
    V -- Close --> Tab
    RO["Plan tab, read-only ?version"] -. no Rebalance button .-> RO
```

Checkpoint 2: the user reviews the preview card (each change in domain words, hours from C#, the
effect on hours and unassigned tasks) and either applies all of it or discards it. Nothing is
saved before Apply. Explanations for the new version are asked for on demand, as today.

## 3. Screen map

| Screen | Route | Page component | Purpose |
|---|---|---|---|
| Plan tab | `/projects/:projectId/plan` | `plan-tab-page` (existing) | Hosts the Rebalance button and dialog |
| Rebalance dialog | none (dialog on the Plan tab) | `plan-tab-page` + `what-if-dialog` | Send, preview, choose, apply, discard |

## 4. Errors and recovery

| Situation (status / code) | What the user sees (in the log, as a reply) | What they can do |
|---|---|---|
| 400 validation (empty, over 500 characters) | Field error under the input: "Write a change, up to 500 characters." | Edit and send |
| 409 `WhatIf.VersionNotCurrent` | "Version {n} is not the current version. Restore it to change it." | Close; restore via Versions |
| 409 `WhatIf.PreviewStale` / `Plans.VersionStale` on apply | "The plan changed after this preview. Send your message again." + **Reload plan** | Reload, resend |
| 400 `WhatIf.ChangesRejected` on apply | "Some changes can no longer be made:" + the rejected changes with reasons | Rephrase and send |
| 503 `WhatIf.LlmNotConfigured` | "The AI model is not set up, so sentences cannot be read. Pins can still be changed on each task." | Close |
| 503 `WhatIf.LlmUnavailable` | "The AI model did not answer. Try again." + **Try again** (resends) | Retry |
| 503 `WhatIf.InvalidModelResponse` (AC9) | "The AI model gave an answer that could not be used. Nothing was changed. Try again or rephrase." + **Try again** | Retry or rephrase |
| 404 project or version | "This plan no longer exists." | Close |
| Network error | "Could not reach the server. Try again." + **Try again** | Retry |

## 5. Screens

### 5.1 Entry on the Plan tab

The summary row gets a quiet **Rebalance** button (icon `message-square`) right after the 7a
Versions button. It is shown only on the current version with a plan; in the read-only view
(`?version`) it is absent (AC10), and the banner's Restore is the way forward.

```
| Plan  5 epics · 18 stories · 52 tasks · 412 h   Version 3 [Current]   [⟲ Versions] [▭ Rebalance] |
```

### 5.2 Rebalance dialog (`what-if-dialog`, shared Dialog size `lg`, heading "Rebalance the plan")

```
+------------------------------------------------------------------------------------------+
| Rebalance the plan                                                                   [x] |
| Describe a staffing change for version 3. You see a preview first; nothing changes until |
| you apply it. Names are sent to the AI model to read your sentence.                      |
|------------------------------------------------------------------------------------------|
| (log, scrolls)                                                                           |
| You: Rahul is on leave for two weeks and pin T14 to Chen                                 |
| PlanForge: Preview for version 3                                                         |
|   +------------------------------------------------------------------------------------+ |
|   | ✓ Leave        Rahul Sharma, 2 weeks = 80 h                                        | |
|   | ✕ Pin          T14 Payment gateway → Chen Li                                       | |
|   |                Not applied: Chen Li does not have the skill this task needs.       | |
|   | This preview cannot be applied. Rephrase your message without the rejected change. | |
|   |                                                             [Discard]              | |
|   +------------------------------------------------------------------------------------+ |
| You: Rahul is on leave for two weeks                                                     |
| PlanForge: Which Rahul do you mean?                                                      |
|   [Rahul Sharma · 40 h a week · Angular 4, C# 3]  [Rahul Verma · 32 h a week · Java 4]    |
| PlanForge: Preview for version 3                                                         |
|   | ✓ Leave        Rahul Sharma, 2 weeks = 80 h                                        | |
|   | Effect         Rahul Sharma 250 → 186 h · Asha Rao 120 → 184 h                     | |
|   |                ⚠ Newly unassigned: none                                            | |
|   |                                                     [Discard]  [Apply as version 4] | |
|------------------------------------------------------------------------------------------|
| Describe a change [Rahul is on leave for two weeks_________________________]  [Send]     |
| Up to 500 characters. Example: "Add a senior Angular developer, 40 h a week".            |
+------------------------------------------------------------------------------------------+
```

**Regions** (reading order): intro (what happens, and that names go to the AI model: NFR-6);
the log (`<ol role="log" aria-label="Rebalance conversation">`, newest last, scrolls); the composer
(not in the scroll area, so it is never hidden: WCAG 2.4.11).

**Preview card** (`what-if-preview`): one row per change, in `changes[]` order:
- Status icon **and** word: "Ready" (✓), "Not applied" (✕), "Needs a choice" (?) from `status`.
- Kind label: Leave, Weekly hours, Add person, Add placeholder, Remove person, Pin, Unpin.
- Detail by kind: Leave "{memberName}, {leaveWeeks} weeks = {leaveHours} h" or "{leaveHours} h";
  Weekly hours "{memberName}, {fromWeeklyHours} → {toWeeklyHours} h a week"; Add person
  "{memberName} from the Resource Pool"; Add placeholder "{placeholderLabel} [Placeholder],
  {toWeeklyHours} h a week" + skill chips (`placeholderSkills`); Remove person "{memberName}; their
  tasks are allocated again"; Pin "{taskId} {taskTitle} → {memberName}"; Unpin "{taskId}
  {taskTitle}". An unknown person shows `mentionedName` in quotes: "“Rahool” is not on this plan
  or in the Resource Pool."
- Rejection line from `rejectionReason` (copy in 5.4).
- Effect (only when `canApply`): `impact.memberHours[]` as "{memberName} {fromHours} → {toHours}
  h" (placeholders tagged), and `impact.newlyUnassignedTasks[]` as "⚠ {taskId} {title}:
  {reason copy}", or "Newly unassigned: none".
- `hasUnrecognisedText`: note "Part of your message did not describe a change and was ignored."
  Shown only when at least one change was found.
- No changes at all (AC8): no card, reply "That message does not describe a change to this plan,
  so nothing was changed. Here you can rebalance the team: leave, weekly hours, adding or removing
  a person, or pinning a task to someone. For example: “Rahul is on leave for two weeks”." No
  Apply, and no unrecognised-text note.
- Buttons: **Discard** always (secondary); **Apply as version {basedOnVersionNumber + 1}**
  (primary) only when `canApply`. Only the newest card has buttons; older cards show a text
  state: "Discarded", "Replaced by a newer preview", "Applied as version {n}" or "Out of date:
  the plan changed".

**Question** (`what-if-question`, AC4): "Which {mentionedName} do you mean?" and one button per
`options[]`: "{name} · {weeklyHours} h a week · {skills joined}"; `onPlan: false` adds "· not on
this plan". No Apply is offered until a person is chosen; choosing sends the check request and
the next reply is a new preview.

**Applied reply**: "Saved as version {number}. Explanations for it can be asked for on the plan."
+ **Compare with version {number − 1}** (opens the 7a comparison as a child dialog) + the
dialog's Close.

**Components**

| Component | Kind | Inputs (DTO field) | Outputs |
|---|---|---|---|
| `plan-tab-page` | page (smart) | `WhatIfStore`, `PlanStore.isCurrent` | opens/closes the dialog |
| `what-if-dialog` | presentational | `entries` (log view), `state` (`idle \| sending \| applying`), `fieldError` | `sent(message)`, `personChosen({changeIndex, memberId})`, `applyRequested`, `discardRequested`, `retryRequested`, `compareRequested(versionId)`, `reloadRequested`, `closed` |
| `what-if-preview` | presentational | `preview` (`WhatIfPreviewResponse`), `actionable`, `closedState` | `applyRequested`, `discardRequested` |
| `what-if-question` | presentational | `question` (`WhatIfQuestionResponse`) | `personChosen(memberId)` |
| `WhatIfStore` | store | API | log entries, current preview, busy and error state |

**States**

| State | When | What is shown |
|---|---|---|
| Empty | dialog opened, no entries | Log shows "No changes yet. Describe one below." |
| Sending | parse or check in flight | Send disabled, button text "Reading…"; log row "Reading your message…" (polite) |
| Applying | apply in flight | Apply "Applying…", Discard and Send disabled; Escape ignored |
| Error | ProblemDetails (§4) | Reply in the log with the §4 copy and its action button |
| Populated | preview, question or applied reply | As the wireframe |
| Stale | `PlanStore` current version id ≠ preview `basedOnVersionId` | Card state "Out of date: the plan changed", no Apply |

**Interactions**: Send (button or Enter in the field) → `parse`; choose a person → `check` with
the preview's requests and that `memberId`; Apply → `apply`; success → `PlanStore` loads the new
version, `PlanVersionsStore` reloads, applied reply shown; Discard → card "Discarded", focus to
the field; Escape or Close → dialog closes, the log is kept in memory for this project until the
page is left (it is never stored).

**Keyboard and focus**: on open, focus goes to the input. Order: close, log buttons (newest card
last), input, Send. Enter sends; Shift+Enter is not needed (single-line input). After a reply,
focus stays in the input, except: a question moves focus to its first option; Apply success
moves focus to "Compare with version {n}". After Discard, focus returns to the input. The log is
`role="log"` (polite); the busy row and each reply's first line are announced, never streamed
text. Close returns focus to the Rebalance button. All buttons ≥ 24 px; nothing is hover-only.

**Responsive**: ≥ 600 px Dialog `lg`; preview rows are a two-column grid (kind | detail). Below
600 px the dialog is full screen, rows stack (kind above detail), buttons wrap full width,
composer sticks to the bottom with 44 px controls.

### 5.3 Versions dialog addition (7a D7.3)

"Made by" for `origin = WhatIf`: "Rebalance: " + each stored change in one short phrase, joined by
"; " (for example "Rebalance: Leave: Rahul Sharma, 80 h; Add placeholder: Senior Angular
developer"). Names from `memberName` (null → "Former member"), labels from `placeholderLabel`.

### 5.4 Copy for rejection reasons (`rejectionReason`)

| Reason | Copy |
|---|---|
| `UnknownPerson` | “{mentionedName}” is not on this plan or in the Resource Pool. |
| `UnknownTask` | No task matches “{taskMention}”. Use the task ID, for example T14. |
| `NotOnPlan` | {memberName} is not on this plan. |
| `AlreadyOnPlan` | {memberName} is already on this plan. |
| `MemberNotQualified` | {memberName} does not have the skill this task needs. |
| `ExceedsAvailableHours` | {memberName} does not have enough available hours for this task. |
| `LeaveLongerThanProject` | The leave is longer than the project. |
| `CapacityOutOfRange` | Weekly hours must be between 0 and the most the Resource Pool allows. |
| `TaskNotPinned` | This task is not pinned. |
| `PinUnchanged` | This task is already pinned to {memberName}. |
| `ConflictingChanges` | This change conflicts with another change for the same person or task. |
| `MissingDetail` | Say how long the leave is, or how many hours a week. |

Placeholders show the text tag "Placeholder" wherever their label appears on the Plan tab (tree,
People table, charts legend), not colour alone.

## 6. Acceptance checklist

- [ ] Rebalance button shows on the current version only; absent in the read-only view.
- [ ] Every state in 5.2 renders with its copy; every §4 error shows its action.
- [ ] Preview rows show status as icon plus word; hours and effects are API values only.
- [ ] Apply appears only when `canApply`; older cards have no buttons and show their text state.
- [ ] A question lists every option and offers no Apply until one is chosen.
- [ ] Keyboard order and focus moves as 5.2; Enter sends; Escape ignored while applying.
- [ ] The log is `role="log"`; replies are announced, no streamed text.
- [ ] Placeholders carry the "Placeholder" text tag on the Plan tab and in previews.
- [ ] Below 600 px the dialog is full screen, rows stack, controls are 44 px.
- [ ] Versions dialog "Made by" shows the Rebalance phrase from 5.3.

## 7. Open questions

1. Is the "Effect" block (hours per person, newly unassigned tasks) wanted in the preview, or
   is the change list enough? It costs one dry-run, which pins need anyway.
2. The intro tells the user that names are sent to the AI model (NFR-6). Keep it?

Design-system changes: icon `message-square` (Lucide) only. No new tokens; the preview card uses
the Data table row rhythm and the skill chip; replies use existing text colours.
