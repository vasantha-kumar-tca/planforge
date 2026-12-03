# Plan: Resource Matcher commentary, checked suggestions and task pins (backlog 5b)

Branch `feat/day5-allocator`, on 5a ([day5a-tasks-allocator](day5a-tasks-allocator.md)) and the plan
hierarchy ([plan-hierarchy](plan-hierarchy.md), [ADR 0040](../adr/0040-plan-hierarchy-checked-in-csharp-with-derived-owners-and-rollups.md),
commit `ac0029b`). Builds [agentic-architecture](agentic-architecture.md) §10 items 9 (the parts 5a
left out), 10 and 11. Where the matcher runs: [ADR 0039](../adr/0039-resource-matcher-reviews-each-plan-version-on-demand.md)
(Accepted 2026-12-02), an on-demand facade per plan version, not a workflow step. Layout follows
ADR 0038. Gate 1 approved on 2026-12-02 (§7). UX: [plan-hierarchy.md](../ux/plan-hierarchy.md),
section "Day 5b: plan commentary and pins". No new package or project.

**Reused:** `PlanAllocator` (with `StoryOwnerSelector`), `CapacityAllocator`,
`AllocationRequestValidator`, `PlanVersion.CreateNext`, `PlanContent`, `TryAddAsync`,
`PlanVersionPresenter`, `TaskStatusClassifier`, `PlanStore`, `plan-tree`. **Being built**
(plan-hierarchy B4, D1, C1–D3): the plan filter, `Filter`/`FilterOptions`/`Charts`,
`plan-filter-bar`, `plan-charts`. **Not built:** everything below except `AgentNames`/`AgentCatalog`
entries and `Llm:Agents` config for the matcher.

## 1. Goal

On the Plan tab the user reads a short explanation of why each task went to whom (or stayed
unassigned), sees suggestions such as "move T2 to Ben so T5 fits Asha" that C# has already proven
fit capacity and skills, and applies one with a click. The user can also pin a task to a person (or
unpin it). Every apply or pin makes a new plan version whose allocation, story owners, roll-ups and
charts C# recomputed.

Acceptance criteria (Given/When/Then):
- **AC1** Given any plan version, when the Plan tab shows it, then commentary is requested once
  automatically and it shows commentary the `AllocationCommentaryVerifier` accepted, or
  "Explanations are being written", or "Explanations unavailable" with Try again; the tree, roll-ups,
  charts and People table are shown in every case.
- **AC2** Given a matcher answer, when suggestions are returned, then each shown suggestion passed
  `AllocationSuggestionChecker` (qualified members, within available hours, no user pin overridden,
  no previously assigned task left unassigned); failed ones are listed collapsed with a C# reason.
  A malformed suggestion (no pins, too many, a task pinned twice, a bad member id, text with a number) is
  dropped without a reason and only the dropped count is logged.
- **AC3** Given the latest version, when the user applies a suggestion or pins/unpins a task, then a
  new version (number + 1) is saved with the allocation, story owners and utilisation recomputed in
  C#, the `201` is filtered like the request, and pins carry forward to later versions; given a
  version that is not the latest (or a lost race), then `409 Plans.VersionStale`.
- **AC4** Every step ships with tests; agent tests use a fake `IChatClient`.

## 2. Design

**Agents.Abstractions**: `TaskPin` (whole task to one person), `AllocationRequest.Pins`, two pin
`UnassignedReason`s, and the `IAllocationReviewer` facade with its records (§3.1).

**Agents**
- `Allocation/CapacityAllocator`: pinned tasks first, in `TaskId` order. A pinned task goes whole to
  its member or stays unassigned, never silently re-routed. Reason order: no pool member qualifies →
  `NoQualifiedMember` (the skill gap is real whatever the pin); the pinned member does not qualify →
  `PinnedMemberNotQualified`; not enough hours → `PinnedMemberOverCapacity`.
- `Allocation/AllocationRequestValidator`: pins name a known task and pool member, at most one per task.
- `Allocation/AllocationSuggestionChecker`: adds a suggestion's pins to the request, re-runs
  `PlanAllocator`, returns accepted (hours diff, newly assigned tasks) or a `RejectionReason`.
- `Tools/CheckAllocationAdjustmentTool` (`check_allocation_adjustment`): thin wrapper over the checker.
- `Agents/ResourceMatcher/`: `AllocationCommentary` (LLM record), `ResourceMatcherStep` (epics,
  stories, tasks with `StoryId`, allocation, story owners, member IDs and skills in JSON-escaped
  delimited blocks); `Prompts/ResourceMatcher.md`.
- `Allocation/AllocationCommentaryVerifier`: drops explanations that contradict C# facts (§4).
- `Allocation/AllocationReviewer`: the facade; step, verifier, checker; maps failures to the outcome.

**Pins and story owners.** Owners stay derived (ADR 0040): `StoryOwnerSelector` runs after
`CapacityAllocator` inside `PlanAllocator`, so a pin or an applied suggestion changes owners only
through the assignments. Owners cannot be pinned, suggestions cannot name an owner, and the checker
reports no owner diff; the new version's tree shows the new owners. An owner diff can be added later
as an additive field on `AcceptedSuggestion`.

**Domain** (`Planning/`): `PinChange(TaskId, Guid? FromMemberId, Guid? ToMemberId)`; `PlanVersion`
gains `PinChanges` (null or non-empty) and `AppliedSuggestionId?`, factory
`CreateNextWithPins(changes, suggestionId?, now)`; a version has an estimate change or pin changes,
never both. `PlanVersionErrors` adds `TaskNotPinned`, `SuggestionNotFound`, `CommentaryNotAvailable` (§3.2).

**Application.Contracts**: `PlanContent` gains `Pins` (read as empty when the stored JSON has none).
`IPlanVersionRepository` gains `FindCommentaryAsync` and `TrySetCommentaryAsync` (writes once; false
if already set).

**Application** (`Services/Plans/`, `Helpers/Plans/`, `Models/Plans/`)
- `Helpers/Plans/NextPlanVersionWriter`: allocate with the stored pool, policy and pins (`content
  with { ... }` keeps epics and stories), build the next version, `TryAddAsync`, present with the
  request's filter. `ChangeTaskEstimateHandler` moves onto it (three users, so extracted, not duplicated).
- `ChangeTaskPinHandler` + validator: pin, repin or unpin one task on the latest version.
- `ApplyAllocationSuggestionHandler`: finds the accepted suggestion in the stored commentary, applies its pins as one change set.
- Both commands carry `PlanFilterRequest Filter`, validated by the existing `PlanFilterRequestValidator`.
- `ReviewPlanVersionHandler`: returns stored commentary or calls `IAllocationReviewer`, stores the
  first verified review, maps outcomes to 503 errors. Returns `PlanCommentaryResponse` only.
- `PlanVersionPresenter`: adds pins, pin changes and commentary (names resolved here).
  `TaskStatusClassifier` is unchanged: both pin reasons are `Unassigned`, so they count in
  `unassignedHours`/`unassignedTaskCount`, roll-ups, charts and `status=Unassigned`, never in
  skill-gap counts or `status=SkillGap` (only `NoQualifiedMember`). The Assignee filter matches
  assignments only, so a task left unassigned by its pin never matches a person (the pin is not an
  assignment); tests added.

**Infrastructure**: `PlanVersions` gains `PinChanges jsonb null`, `AppliedSuggestionId text null`,
`Commentary jsonb null`; migration `AddPlanPinsAndCommentary`; `TrySetCommentaryAsync` is a
conditional update (`WHERE Commentary IS NULL`), owner-filtered.

**Api** (`Endpoints/Plans/PlanVersionEndpoints`): three routes (§3.2); the two that create a
version bind the plan filter query like `estimate-changes`.

**src/web** (`features/projects`): `plan.model` additions; `plan-api.service` (3 calls, the two
writes send the current filter); `PlanStore` (commentary state per version id, kept apart from the
filtered version so a filter change never re-requests it; pin; apply; reload on 409/404 as in 5a);
feature components `allocation-commentary` and `pin-member-dialog`; pin badge and pin actions in
`plan-tree` task rows and the task details panel. Placement and copy: the UX section above.

Patterns: Facade (`IAllocationReviewer`, ADR 0023/0039); Specification-style checker (re-runs the
allocator, so "fits" has one definition).

## 3. Contracts

### 3.1 Library

```csharp
public sealed record TaskPin(string TaskId, MemberId MemberId);
public sealed record AllocationRequest(IReadOnlyList<PlanTask> Tasks, PoolAvailability Pool, AllocationPolicy Policy,
    int ProjectWeeks, IReadOnlyList<TaskPin> Pins);                       // Pins added; PlanTask has StoryId
public interface IAllocationReviewer
{
    Task<AllocationReviewResult> ReviewAsync(AllocationReviewRequest request, CancellationToken cancellationToken);
}
public sealed record AllocationReviewRequest(IReadOnlyList<PlanEpic> Epics, IReadOnlyList<PlanStory> Stories,
    AllocationRequest Input, AllocationResult Allocation);              // Allocation includes StoryOwners
public sealed record AllocationReviewResult(AllocationReviewOutcome Outcome, AllocationReview? Review); // Review set only when Completed
public enum AllocationReviewOutcome { Completed, LlmNotConfigured, LlmUnavailable, InvalidModelResponse }
public sealed record AllocationReview(IReadOnlyList<AllocationExplanation> Explanations,
    IReadOnlyList<AcceptedSuggestion> Accepted, IReadOnlyList<RejectedSuggestion> Rejected);
public sealed record AllocationExplanation(string TaskId, MemberId? MemberId, string Text);
public sealed record SuggestedChange(IReadOnlyList<TaskPin> Pins, string Reason);         // Reason: LLM text, capped
public sealed record AcceptedSuggestion(string SuggestionId, SuggestedChange Change,
    IReadOnlyList<MemberHoursChange> HoursChanges, IReadOnlyList<string> NewlyAssignedTaskIds,
    IReadOnlyList<MovedTask> MovedTasks);   // IDs SG1..SGn by C#; Moved = unpinned-by-suggestion tasks whose person changed
public sealed record MovedTask(string TaskId, MemberId NewMemberId);   // the presenter adds the name
public sealed record MemberHoursChange(MemberId MemberId, decimal FromHours, decimal ToHours);
public sealed record RejectedSuggestion(SuggestedChange Change, RejectionReason Reason, string? AffectedTaskId);
// AffectedTaskId: the task that failed (unknown, unqualified, over hours, user-pinned) or would be left unassigned; null for NoChange
public enum RejectionReason { UnknownTask, UnknownMember, MemberNotQualified, ExceedsAvailableHours,
    WouldUnassignOtherTask, ConflictsWithUserPin, NoChange }
```

Suggestion IDs are `SG1..SGn`, so they never read like story IDs (`S1.2`). Tool
`check_allocation_adjustment({ pins: [{ taskId, memberId }] })` → `{ accepted, reason?,
hoursChanges: [{memberId, fromHours, toHours}], newlyAssignedTaskIds[], movedTasks: [{taskId, newMemberId}],
affectedTaskId? }`;
malformed input → error result. Limits (named constants in `Allocation/AllocationReviewLimits`): at
most 5 suggestions kept, 3 pins per suggestion, 400 characters per text.

### 3.2 HTTP (base `/api/projects/{projectId}/plan-versions/{versionId}`)

| Route | Result |
|---|---|
| `POST /pin-changes?<filter>` `{ taskId, memberId: guid \| null }` (null = unpin; a new member on a pinned task repins in one call) | `201 PlanVersionResponse` (filtered) + `Location`; `400` validation (unknown task, member not in the version's pool, unpin of an unpinned task, the filter errors of plan-hierarchy §3.4); `404 Plans.VersionNotFound`; `409 Plans.VersionStale` |
| `POST /suggestions/{suggestionId}/apply?<filter>` (no body) | `201` (filtered) + `Location`; `400` filter errors; `404 Plans.VersionNotFound` / `Plans.SuggestionNotFound`; `409 Plans.VersionStale` |
| `POST /commentary` (no body, no filter; idempotent) | `200 PlanCommentaryResponse`; `404`; `503` `Plans.CommentaryLlmNotConfigured` / `Plans.CommentaryLlmUnavailable` / `Plans.CommentaryInvalid` |

`<filter>` = `q`, `assignee`, `layer`, `status` as in plan-hierarchy §3.4.

`PlanVersionResponse` additions (5a and hierarchy fields unchanged):

```jsonc
{ "pinChanges": [ { "taskId": "T2", "fromMemberId": "guid" | null, "fromMemberName": "Asha" | null,
      "toMemberId": "guid" | null, "toMemberName": "Ben" | null } ] | null,
  "appliedSuggestionId": "SG1" | null,
  "tasks": [ { /* existing fields incl. storyId, epicId, status */ "pinnedMemberId": "guid" | null, "pinnedMemberName": "Ben" | null,
    "unassignedReason": "NoQualifiedMember|InsufficientCapacity|PinnedMemberNotQualified|PinnedMemberOverCapacity" | null } ],
  "commentary": PlanCommentaryResponse }
```

```jsonc
PlanCommentaryResponse = { "versionId": "guid", "status": "NotRequested|Ready",
  "explanations": [ { "taskId": "T1", "memberId": "guid" | null, "memberName": "Asha" | null, "text": "…" } ],
  "suggestions": [ { "suggestionId": "SG1", "reason": "…", "pins": [ { "taskId", "memberId", "memberName" } ],
    "hoursChanges": [ { "memberId", "memberName", "fromHours", "toHours" } ], "newlyAssignedTaskIds": ["T5"], "movedTasks": [ { "taskId": "T7", "memberId": "guid", "memberName": "Ben" | null } ] } ],
  "rejected": [ { "reason": "…", "rejectionReason": "WouldUnassignOtherTask", "affectedTaskId": "T4" | null, "pins": [ { "taskId", "memberId", "memberName" | null } ] } ] }
```

Commentary is whole-plan and never filtered; the UI looks up a task's explanation by `taskId`.
"Unavailable" is not stored: it is the client state after a `503` (ADR 0039). Each `503` carries
the `code` extension; `Plans.CommentaryLlmNotConfigured` (no model, retry cannot help) is distinct
from `Plans.CommentaryLlmUnavailable` and `Plans.CommentaryInvalid` (retry allowed). Pin member choices
are `members[]` (the version's pool snapshot, whole plan). Task status: both pin reasons are
`Unassigned` (§2).

**Angular**: `TaskPinChange`, `PlanCommentary`, `AllocationExplanation`, `AllocationSuggestion`,
`RejectedSuggestion`, `MemberHoursChange`; `PlanTask` adds `pinnedMemberId`, `pinnedMemberName`;
`UnassignedReason` union adds the two pin reasons; `CommentaryViewState = 'idle' | 'loading' | 'ready' | 'unavailable'` plus a store field
`commentaryUnavailableReason: 'NotConfigured' | 'Failed' | null` set from the 503 `code`; Try again
only for `Failed`. Rejected suggestions add `affectedTaskId`, accepted ones `movedTasks` (`MovedTask`: `taskId`, `memberId`, `memberName`).

## 4. Flow

**Main: view, then apply a suggestion**
1. UI loads `GET plan-versions/latest?<filter>`; `commentary.status` is `NotRequested`, so the store
   calls `POST /commentary` once for that version id and shows the tree meanwhile.
2. `ReviewPlanVersionHandler` loads the version; none stored → `IAllocationReviewer.ReviewAsync`
   with the stored content's hierarchy, request and allocation.
3. `ResourceMatcherStep` runs with `check_allocation_adjustment`; `AgentStepRunner` validates the
   schema (one repair round).
4. `AllocationCommentaryVerifier` keeps an explanation only if: the task exists; with a member, that
   (task, member) pair is in `Assignments`; without one, the task is in `Unassigned`; the text has no
   number other than inside a known task, story or epic ID; length ≤ cap. Duplicates per
   (task, member) → first kept. No explanation survives while tasks exist → `InvalidModelResponse`.
5. `AllocationSuggestionChecker` per suggestion: unknown task/member; member not qualified; a pin on
   a user-pinned task to someone else (`ConflictsWithUserPin`); re-run allocator with the pins added;
   a suggested pin unassigned (`ExceedsAvailableHours`); a task assigned before now unassigned
   (`WouldUnassignOtherTask`); same assignments (`NoChange`). Otherwise accepted with the hours diff.
6. Handler `TrySetCommentaryAsync`; on false reads the stored one; returns `200`.
7. User clicks Apply SG1 → `POST suggestions/SG1/apply?<filter>` →
   `ApplyAllocationSuggestionHandler`: filter valid, version found and latest, suggestion in stored
   commentary → `PinChange`s → `NextPlanVersionWriter` (allocator with pins, which recomputes the
   owners; `CreateNextWithPins`; `TryAddAsync`; filtered presenter) → `201`. The new version starts
   `NotRequested`, so step 1 repeats for it.

**Failure**: model down → facade `LlmUnavailable` → `503 Plans.CommentaryLlmUnavailable`; nothing
stored; the tree stays and shows "Explanations unavailable. Try again." Stale apply → `409` → UI
reloads latest with the current filter (5a behaviour).

The workflow is unchanged by 5b (topology 4 comes from ADR 0040).

## 5. Tests (each step ships its own)

- **Agents (pure)**: allocator pins (pinned first, whole, the three reasons in order, other pins
  untouched, order independence, owners follow pinned assignments); validator (unknown pin
  task/member, two pins on a task); checker (every `RejectionReason`, accepted diff with moved tasks and their new member, a swap that fits
  an unassigned task); tool (malformed input, unknown IDs); verifier (each §4 rule, IDs allowed, all
  dropped → invalid).
- **Agents (fake `IChatClient`)**: happy path; tool routed to checker; garbled JSON twice; no
  client; exception; cancellation; hierarchy in delimited blocks; suggestion text cannot change the
  allocation.
- **Domain**: `CreateNextWithPins` numbering, empty change list rejected, both change kinds impossible.
- **Application**: pin/unpin/repin (validation, stale, lost race, pins kept by estimate edits,
  owner recomputed); apply (unknown suggestion, no commentary, stale, success); both writes filtered,
  bad filter rejected; review (stored returned without a call, each outcome stores nothing, lost
  race returns the stored one); presenter (names incl. moved-task assignee, deleted member, pin reasons are `Unassigned` in
  totals and `status=Unassigned`).
- **Infrastructure** (PostgreSQL): new columns round trip; `TrySetCommentaryAsync` writes once,
  owner filter; content JSON without `Pins` reads as empty.
- **Api**: every §3.2 status code, `Location`, the filter echo on both `201`s.
- **web**: commentary states (loading, ready, unavailable + Try again, empty suggestions), one
  request per version and none on a filter change; Apply → new version + commentary requested; pin,
  repin, unpin from the tree row and the details panel; pin reasons rendered; 409/404 reload keeps
  the filter.

## 6. Work breakdown (|| = can run in parallel)

0. [ux-designer · create-wireframe] Section "Day 5b: plan commentary and pins" in
   `docs/ux/plan-hierarchy.md` (replaces the `planning-run.md` §5.8 addendum): commentary placement
   on the Plan tab, suggestion cards, collapsed rejected list, pin control in tree rows and the task
   panel, pin badge and reason copy. Gaps go back into §3. **In progress, before build.**
1. [ai-agent-engineer · add-maf-agent] §3.1 contracts first (**contract gate**), then pins in
   allocator and validator, checker, tool, matcher step and prompt, verifier, `AllocationReviewer`
   registration, all with tests.
2. [backend-dev · add-use-case] Domain, Contracts, migration and repository,
   `NextPlanVersionWriter`, three handlers, presenter, endpoints, with tests (Domain, Application,
   Infrastructure, Api). (after the contract gate of 1 and plan-hierarchy B4; || rest of 1, using a
   fake `IAllocationReviewer`)
3. [frontend-dev · add-angular-feature] model, api service, store, `allocation-commentary`,
   `pin-member-dialog`, pin actions in `plan-tree` and the task panel, with tests. (after 0, §3 and
   plan-hierarchy C1–C3; || 1, 2)
4. [docs-sync · update-codebase-tour] `Agents/ResourceMatcher/`, `AllocationSuggestionChecker`,
   `AllocationCommentaryVerifier`, the three handlers; `docs/architecture.md` (matcher outside the
   workflow, ADR 0039); ADR index status for 0039. (after 1–3)

No test-engineer step: each owner writes the tests for its step (fake `IChatClient` included).
devex-engineer adds `IAllocationReviewer` to the facade lists in `.claude/rules/architecture.md` and
`agent-framework.md` (ADR 0039 is accepted). After 3, ux-designer runs a UX review; code-reviewer
reviews each step.

AC map: AC1 → 0, 1, 2, 3; AC2 → 1, 3; AC3 → 1 (pins), 2, 3; AC4 → every step.

## 7. Risks and open questions

**Product owner decisions (Gate 1, 2026-12-02)**
1. **Commentary** is requested automatically, once per new plan version, and stored.
2. **Pins are whole-task only**, so suggestions are reassignments and swaps, not splits (`TaskPin`
   has no hours; `PortionBelowMinimumSplit` and `HoursDoNotMatchEstimate` are dropped). Pinning a
   member who does not qualify is allowed and shown as `PinnedMemberNotQualified`.
3. **Rejected suggestions** are shown collapsed with their reason.
4. **ADR 0039** is accepted.

Decided here (C# decides, ADR 0014): pin-reason tasks are `Unassigned`, not skill gap, and do not
match the Assignee filter; rejected suggestions carry `affectedTaskId` and accepted ones
`movedTasks`, both cheap by-products of the checker's allocator re-run. Product owner
(2026-12-03): an accepted suggestion shows each moved task's new assignee, so `movedTasks` carries
the task and the new member (name null for a former member, set by the presenter).

For ux-designer: plan-hierarchy UX §5.4 says status Unassigned matches `InsufficientCapacity`; it
now also matches the two pin reasons.

Risks:
- The verifier's "no numbers except IDs" rule may drop useful text; the prompt says numbers come
  from the plan, and tests pin the rule.
- Two tabs can each pay for one LLM call on a new version; only the first is stored (ADR 0039).
- Versions saved before 5b lack `Pins` in their content JSON; the read model defaults it to empty
  (tested), so no second database reset.

## 8. ADRs and departures

- [ADR 0039](../adr/0039-resource-matcher-reviews-each-plan-version-on-demand.md) (Accepted 2026-12-02).
- Departures from the architecture plan: the matcher is a facade, not an executor (no retry edge,
  no topology change); `SuggestedPin(TaskId, MemberId, Hours, Reason)` becomes `SuggestedChange`
  with whole-task `TaskPin`s, and the tool takes a pin list; `AllocationReview` is stored beside the
  version, not inside `PlanProposal`; `NoChange` is a new `RejectionReason`.
