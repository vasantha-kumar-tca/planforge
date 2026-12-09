# Plan: Blueprint chat limits come from the server

Scope: the blueprint feedback chat (ADR 0055) only. The swap-suggestion chat (ADR 0054) is out
of scope and keeps its own behaviour.

## 1. Goal

A delivery manager who opens **Give feedback** at checkpoint 1 sees the real message length and
message count before typing anything, and they always match what the API enforces. Today the web
app guesses 500 characters (`BLUEPRINT_CHAT_DEFAULT_MAX_CHARACTERS`) and shows no turns note until
the first answer; if an operator sets `BlueprintChat:MaxMessageCharacters` to 300, the UI accepts
a 400-character message and the API refuses it. After this change the blueprint response carries
the configured limits, the web app has no hard-coded limit, and the chat cannot be opened when the
limits are missing.

Acceptance criteria covered: AC1 (§2, §3, step 1), AC2 (§5, step 2), AC3 (step 2), AC4 (§5,
step 2), AC5 (§4, step 2), AC6 (§6).

## 2. Design

**Where the limits travel: on `GET .../runs/{runId}/blueprint`.** The web already loads this
response when the run reaches checkpoint 1 (`BlueprintReviewStore`), and the discussion store
already resets on every new blueprint. Adding one nullable field there costs no new request, no
new endpoint and no new loading or error state. A separate `GET .../blueprint/discussion/limits`
would need its own loading, error and retry states for two integers that change only with
configuration. The planning run response (`PlanningRunResponse`) was rejected: it is polled and
streamed for every stage and is not about the blueprint.

The field is filled **only when the run's status is `AwaitingBlueprintReview`**, the same check
`DiscussBlueprintHandler` makes before it answers. So "limits present" means exactly "the
discussion endpoint will accept a turn now". Otherwise the field is `null`.

- **ReqMapper.Domain**: no change.
- **ReqMapper.Application.Contracts**: no change. `BlueprintChatLimits(MaxTurns,
  MaxMessageCharacters)` is already registered as a singleton by Infrastructure.
- **ReqMapper.Application**:
  - `Models/BlueprintDiscussion/BlueprintDiscussionLimitsResponse` (new record): the limits as
    the client sees them, so the API shape does not depend on the Contracts record.
  - `Models/Planning/BlueprintResponse`: new last positional parameter
    `BlueprintDiscussionLimitsResponse? DiscussionLimits`.
  - `Models/Planning/BlueprintMappings.ToResponse(stored, runId, discussionLimits)`: takes the
    limits (or `null`) and passes them through. No default value: each caller says what it means.
  - `Services/Planning/GetPlanningRunBlueprintHandler`: gets `BlueprintChatLimits` injected;
    passes `new BlueprintDiscussionLimitsResponse(limits.MaxTurns, limits.MaxMessageCharacters)`
    when `run.Status == PlanningRunStatus.AwaitingBlueprintReview`, else `null`.
  - `Services/Plans/ExportPlanDeckHandler`: passes `null` (the deck has no chat).
  - `DiscussBlueprintHandler`, `DiscussBlueprintValidator`: unchanged (AC5, server validation).
- **ReqMapper.Infrastructure**: no change. `BlueprintChatOptions` stays the one source; the
  existing `AddBlueprintChat()` maps it to `BlueprintChatLimits`. Dependency direction is
  untouched: Application reads the Contracts record, never the options class.
- **ReqMapper.Api**: no code change; the endpoint already returns `BlueprintResponse`. The
  OpenAPI document picks up the new field.
- **ReqMapper.Agents.\***: no change.
- **src/web**:
  - `models/planning.model.ts`: `BlueprintDiscussionLimits` interface; `TechBlueprint` gains
    `discussionLimits: BlueprintDiscussionLimits | null`.
  - `data-access/blueprint-discussion-messages.ts`: remove `BLUEPRINT_CHAT_DEFAULT_MAX_CHARACTERS`;
    add `blueprintChatTurnsAllowedNote(maxTurns)` and `BLUEPRINT_CHAT_UNAVAILABLE_NOTE`.
  - `data-access/blueprint-discussion.store.ts`: reads the starting limits from
    `BlueprintReviewStore.blueprint().discussionLimits`; the newest answer's figures replace them
    (AC5). `chat` becomes `BlueprintChatView | null` (null = no limits = no chat); new read-only
    `available` signal; `open()` and `ask()` do nothing when unavailable; `isOpen` is false when
    unavailable.
  - `components/review-action-bar`: new input `discussionAvailable` (default `false`, so the
    button is safe when the page forgets it); the button is `unavailable` and a note explains why.
  - `components/blueprint-discussion-dialog`: turns note before the first answer uses
    `blueprintChatTurnsAllowedNote(remainingTurns)`; otherwise unchanged.
  - `pages/blueprint-tab-page`: renders the dialog with `@if (discussion.chat(); as chat)`; binds
    `[discussionAvailable]="discussion.available()"`.

Patterns: none new. Same "limits on the response" pattern the discussion response already uses;
nullable field as the explicit "not available" signal rather than a guessed default.

**ADR**: none. This extends ADR 0055 (limits from `BlueprintChat:*`, enforced by the use case)
without a new project, package, dependency or pattern; this plan records the decision.

## 3. Contracts

C#:

```csharp
// ReqMapper.Application/Models/BlueprintDiscussion/BlueprintDiscussionLimitsResponse.cs
/// <summary>How long a blueprint discussion may be; from BlueprintChat configuration.</summary>
/// <param name="MaxTurns">The most messages one discussion can hold.</param>
/// <param name="MaxMessageCharacters">The most characters one message can have.</param>
public sealed record BlueprintDiscussionLimitsResponse(int MaxTurns, int MaxMessageCharacters);

// BlueprintResponse: appended last
BlueprintDiscussionLimitsResponse? DiscussionLimits  // null unless the run awaits the blueprint review

// BlueprintMappings
public static BlueprintResponse ToResponse(
    this StoredBlueprint stored, PlanningRunId runId, BlueprintDiscussionLimitsResponse? discussionLimits)

// GetPlanningRunBlueprintHandler
public sealed class GetPlanningRunBlueprintHandler(IPlanningRunRepository runs, BlueprintChatLimits limits)
```

Endpoint (unchanged route and status codes): `GET /api/projects/{projectId}/planning-runs/{runId}/blueprint`
→ 200 `BlueprintResponse`; 404 run/project; 409 `Planning.NoBlueprintYet`. New JSON field:

```json
{ "runId": "…", "status": "AwaitingBlueprintReview", "…": "…",
  "discussionLimits": { "maxTurns": 8, "maxMessageCharacters": 500 } }
```

`"discussionLimits": null` when the run status is anything but `AwaitingBlueprintReview`
(`Running` while applying the decision, `PlanReady`, `Completed`, `Failed`, legacy
`BlueprintApproved`).

`POST .../blueprint/discussion`: unchanged; `remainingTurns` and `maxMessageCharacters` per turn
stay (AC5).

TypeScript:

```ts
/** `BlueprintDiscussionLimitsResponse`: the configured limits of the blueprint discussion. */
export interface BlueprintDiscussionLimits {
  readonly maxTurns: number;
  readonly maxMessageCharacters: number;
}
// TechBlueprint, appended:
/** Null when the run is not waiting for the review: the discussion cannot be used. */
readonly discussionLimits: BlueprintDiscussionLimits | null;
```

`BlueprintChatView` (store view model) changes: `remainingTurns: number` (was `number | null`;
starts at `maxTurns`), `maxMessageCharacters: number` (unchanged type, now never a guess).
`BlueprintDiscussionStore.chat: Signal<BlueprintChatView | null>`; new
`available: Signal<boolean>`.

## 4. Flow

Main scenario (limits 300 characters, 8 turns):

1. The run reaches `AwaitingBlueprintReview`; `BlueprintReviewStore` calls `getBlueprint`.
2. `GetPlanningRunBlueprintHandler` finds the run and blueprint; status matches, so it maps
   `BlueprintChatLimits` (from `BlueprintChatOptions`) into `discussionLimits: {8, 300}`.
3. The discussion store resets on the new blueprint: `remainingTurns = 8`,
   `maxMessageCharacters = 300`; `available = true`.
4. The user presses **Give feedback**; the dialog shows "Up to 300 characters.", the field's
   `maxlength` is 300, and the note reads "Up to 8 messages in this conversation."
5. The user sends; the response's `remainingTurns` (7) and `maxMessageCharacters` (300) replace
   the values; the note reads "7 more messages in this conversation."
6. Start a new conversation (`reset()`) goes back to the blueprint's limits, not to a constant.

Failure (limits absent): the run is `Running`/`ApplyingDecision` or the response has no field
(older API) → `discussionLimits` is `null`/missing → `available = false`, `chat = null`: the
dialog is not rendered, **Give feedback** is unavailable with the note, `open()` and `ask()` are
no-ops. A missing field is read as `null` (`?? null` in the store), never as a number.

A refresh that returns a blueprint without limits while the dialog is open: the store resets on
the new blueprint, `isOpen` turns false and the dialog closes; focus goes to the Give feedback
button as on any close (it stays focusable because `unavailable` uses `aria-disabled`).

## 5. UX

Spec: [docs/ux/blueprint-discussion.md](../ux/blueprint-discussion.md) (updated §5.1, §5.2
states and copy). Summary:

Review action bar when the discussion is unavailable (and not busy):

```
| 3 of 6 reviewed · 1 swap pending   [Give feedback](unavailable) [Approve blueprint] |
| Feedback is available while the blueprint waits for review.                         |
```

- **Give feedback** uses the Button `unavailable` state (`aria-disabled="true"`, stays in the tab
  order, ignores activation) plus a visible note linked with `aria-describedby`, so the reason is
  text, not only the greyed style. While `busy` (applying) the existing busy behaviour wins and
  the note is not shown (the "Applying" note already explains).
- Dialog, before the first answer: hint "Up to {maxMessageCharacters} characters."; field
  `maxlength` the same; turns note "Up to {remainingTurns} messages in this conversation."
  ("Up to 1 message in this conversation."). After an answer: existing "{n} more messages…".
- States (dialog): Empty now also shows the turns note; Unavailable is new and means "dialog not
  rendered". Loading of the limits is the blueprint's existing loading view; an error loading
  the blueprint is the existing failed view. No new state inside the dialog.
- Keyboard and focus unchanged. Copy in domain words. No new tokens or shared patterns.

## 6. Tests

`ReqMapper.Application.Tests`

- `GetPlanningRunBlueprintHandlerTests`: awaiting review → `DiscussionLimits` equals the injected
  limits (use non-default values, e.g. 3 turns, 300 characters, so a hard-coded 8/500 fails);
  approved blueprint / run `PlanReady` → `null`; run `Running` with a proposed blueprint only →
  `null`; not found and no blueprint paths unchanged.
- `ExportPlanDeckHandlerTests` (or deck mapper tests): still pass with `null` limits.
- `DiscussBlueprintHandlerTests`: unchanged; still green (AC5).

`ReqMapper.Api.IntegrationTests`

- `PlanningRunEndpointsTests`: GET blueprint at checkpoint 1 returns
  `discussionLimits.maxTurns` and `.maxMessageCharacters` from configuration, with the factory
  overriding `BlueprintChat:MaxMessageCharacters=300` (AC2 server side); after approval the field
  is JSON `null`.
- `BlueprintDiscussionEndpointsTests`: a 301-character message is refused with that override
  (proves UI value and API rule share one source).

Vitest

- `blueprint-discussion.store.spec.ts`: limits from the blueprint before any turn (300/3, not 500);
  answer figures replace them; `reset()` restores the blueprint's limits; `discussionLimits: null`
  → `available` false, `chat` null, `open()` leaves `isOpen` false, `ask()` sends nothing; field
  missing on the payload → same as null; new blueprint without limits closes an open dialog;
  too-long check uses the blueprint's 300.
- `blueprint-discussion-dialog.component.spec.ts`: hint and `maxlength` show the view's 300;
  allowed-turns note before any reply, "more messages" note after.
- `review-action-bar.component.spec.ts`: `discussionAvailable=false` → button `aria-disabled`,
  note visible and referenced by `aria-describedby`, click emits nothing; busy hides the note.
- `blueprint-tab-page.component.spec.ts`: no dialog rendered and button unavailable when the
  blueprint has no limits.
- `planning-api.service.spec.ts`: no change needed beyond fixtures.
- Fixtures: `planning.testing.ts` blueprint builder gains `discussionLimits` (default
  `{ maxTurns: 8, maxMessageCharacters: 500 }`, overridable); `blueprint-chat.testing.ts` keeps
  its response values.
- AC3 check: `grep -r "BLUEPRINT_CHAT_DEFAULT\|= 500" src/web/src/app/features/projects` finds
  nothing outside `testing/` and specs.

## 7. Work breakdown (one developer brief)

1. [developer · add-use-case] Add `BlueprintDiscussionLimitsResponse`; extend `BlueprintResponse`
   and `BlueprintMappings.ToResponse`; inject `BlueprintChatLimits` into
   `GetPlanningRunBlueprintHandler` and fill the field only for `AwaitingBlueprintReview`; pass
   `null` in `ExportPlanDeckHandler`. Tests: Application handler tests; Api integration tests
   with the 300-character override (load `write-backend-tests`).
2. [developer · add-signal-store] Web: model field and interface; remove
   `BLUEPRINT_CHAT_DEFAULT_MAX_CHARACTERS`; store reads blueprint limits, `chat` nullable,
   `available`; new copy in `blueprint-discussion-messages.ts`; review action bar input and note
   (`build-ui-component`); dialog turns note; page wiring. Specs per §6
   (`write-frontend-tests`). Depends on §3 only, so it can start in parallel with step 1.
3. [developer · update-codebase-tour] No tour change: no new place to look. Confirm
   `docs/codebase-tour.md` needs nothing and say so under `Checks:`.

## 8. Risks and open questions

- **Older API build behind a newer web app** (or a stale cache): the field is missing, so Give
  feedback is unavailable rather than guessing. Intended by AC4; demo only if versions differ.
- **Run status vs. blueprint data**: `status` in the response follows the data, while
  `discussionLimits` follows the run. A run applying the decision shows `AwaitingBlueprintReview`
  data with `null` limits; that is correct (the discussion endpoint would return 409).
- Open question for the user: none blocking. The unavailable note copy ("Feedback is available
  while the blueprint waits for review.") is proposed; change it at gate 1 if preferred.

## 9. ADRs written

None. Recorded here as an extension of ADR 0055.
