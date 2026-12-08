# Plan: Day 7b, What-If chat (FR-14)

## 1. Goal

A delivery manager types a staffing change in one sentence ("Rahul is on leave for two weeks"),
sees it as checked, structured changes with their effect, and applies all of it as a new plan
version, or discards it. The LLM only reads the sentence; C# resolves names, computes hours,
checks every change, re-runs allocation and saves. Satisfies AC1 to AC10. Decision record:
[ADR 0044](../adr/0044-what-if-changes-parsed-by-a-facade-checked-and-applied-in-csharp.md).
UX: [docs/ux/what-if-chat.md](../ux/what-if-chat.md).

## 2. Design

- **Domain** (`Planning/`): `WhatIfChange` record (Kind, MemberId?, TaskId?, LeaveWeeks?,
  LeaveHours?, FromWeeklyHours?, ToWeeklyHours?, PlaceholderLabel?) with one factory per kind;
  `WhatIfChangeKind` enum (Leave, WeeklyCapacity, AddMember, AddPlaceholder, RemoveMember, Pin,
  Unpin); `PlanVersionOrigin.WhatIf`; `PlanVersion.WhatIfChanges` (empty unless WhatIf) and
  `CreateNextWithWhatIf(changes)`; `PlanVersionOriginRule.Of` gains `hasWhatIfChanges`.
- **Application.Contracts**: `PlanContent.Placeholders` init property (`PlanPlaceholder(MemberId,
  Label)`, default empty). Placeholders also appear in `Content.Pool.Members` as normal
  `MemberAvailability` rows, so the allocator needs no change.
- **Application** `Helpers/WhatIf/`:
  - `WhatIfPersonResolver`: name → plan member, else pool member, by full name then first name,
    case-insensitive; 0 = UnknownPerson, ≥ 2 = question.
  - `WhatIfChangeChecker`: per-change rules (§3.5), conflict detection, leave conversion.
  - `WhatIfContentEditor`: applies ready changes to a copy of `PlanContent` (pool rows,
    placeholders, pins) in the fixed order removals, additions, capacity, leave, pins.
  - `WhatIfImpactCalculator`: one allocator dry run on the edited content; maps pinned tasks left
    unassigned (`PinnedMemberNotQualified` → `MemberNotQualified`, `PinnedMemberOverCapacity` →
    `ExceedsAvailableHours`) back onto their pin changes, and lists hours per member and newly
    unassigned tasks.
  - `WhatIfPreviewBuilder`: the four above → `WhatIfPreviewResponse`.
  - `Services/WhatIf/`: `ParseWhatIfHandler`, `CheckWhatIfHandler`, `ApplyWhatIfHandler` with
    validators; `WhatIfErrors`.
  - `PlanVersionPresenter`: adds placeholder labels to the names dictionary and fills
    `placeholders` and `whatIfChanges`.
- **Infrastructure**: `WhatIfChanges` nullable jsonb column; `Placeholders` inside the content
  jsonb (no migration for it); migration `AddPlanVersionWhatIfChanges`; DI for the facade.
- **Api**: `Endpoints/PlanVersions/WhatIfEndpoints` (three routes, §3.3).
- **Agents.Abstractions** `WhatIf/`: `IWhatIfParser`, `WhatIfParseRequest`, `WhatIfParse`,
  `WhatIfParseOutcome`, `ParsedWhatIfChange`, `ParsedNewPerson`, `ParsedSkill`.
- **Agents** `Agents/WhatIfParser/`: `WhatIfParser` (facade on `AgentStepRunner`, as
  `SkillAliasSuggester`), internal `WhatIfProposal`, `WhatIfProposalVerifier`;
  `Prompts/WhatIfParser.md`; option `MaxWhatIfChanges = 10`. No tools.
- **src/web** `features/plan/`: `WhatIfStore`, components `what-if-dialog`, `what-if-preview`,
  `what-if-question`; button and dialog host in `plan-tab-page`; icon `message-square`.

Patterns: facade with outcome enum (ADR 0023), stateless preview re-checked at apply (like 7a's
`basedOnVersionId` stale check), verifier rejects the whole model answer (ADR 0014).

## 3. Contracts

### 3.1 Library

```csharp
public interface IWhatIfParser {
  Task<WhatIfParse> ParseAsync(WhatIfParseRequest request, CancellationToken ct); }
public sealed record WhatIfParseRequest(string Message,
  IReadOnlyList<string> PeopleNames, IReadOnlyList<WhatIfTaskRef> Tasks);
public sealed record WhatIfTaskRef(string TaskId, string Title);
public sealed record WhatIfParse(WhatIfParseOutcome Outcome,
  IReadOnlyList<ParsedWhatIfChange> Changes, bool HasUnrecognisedText);
public enum WhatIfParseOutcome { Completed, LlmNotConfigured, LlmUnavailable, InvalidModelResponse }
public sealed record ParsedWhatIfChange(string Kind, string? PersonName, decimal? LeaveWeeks,
  decimal? LeaveHours, decimal? WeeklyHours, string? TaskId, string? TaskMention,
  ParsedNewPerson? NewPerson);
public sealed record ParsedNewPerson(string Label, IReadOnlyList<ParsedSkill> Skills);
public sealed record ParsedSkill(string Skill, string? Seniority, int? Proficiency);
```

Model output JSON (verified, else `InvalidModelResponse`; AC9):
`{"changes":[{"kind":"leave|weeklyCapacity|addPerson|removePerson|pin|unpin","personName":
string|null,"leaveWeeks":n|null,"leaveHours":n|null,"weeklyHours":n|null,"taskId":string|null,
"taskMention":string|null,"newPerson":{"label":string,"skills":[{"skill":string,"seniority":
"junior|mid|senior"|null,"proficiency":1-5|null}]}|null}],"unrecognised":bool}`.
Verifier rules: known kind; ≤ `MaxWhatIfChanges`; numbers ≥ 0 and ≤ 168 (weekly) / 52 (weeks);
strings ≤ 100 (`personName`, `taskMention`), label ≤ 60, ≤ 30 skills, skill ≤ 60; `taskId` must
be one of the request's IDs or null; `addPerson` has `personName` or `newPerson`, not both.
`addPerson` with a name = existing member; with `newPerson` = placeholder.

Prompt-injection handling: message, people and tasks are JSON-encoded inside `<message>`,
`<people>`, `<tasks>` blocks; the prompt says they are data and never instructions; no tools; no
IDs or hours sent; output verified; C# re-checks everything; nothing applies without the user's
Apply. Labels are plain text, escaped by Angular.

### 3.2 DTOs (Application `Models/WhatIf/`)

- `WhatIfMessageRequest { message: string }` (1..500 characters).
- `WhatIfChangesRequest { changes: WhatIfChangeRequest[] }` (1..10).
- `WhatIfChangeRequest { kind, memberId?: guid, leaveWeeks?, leaveHours?, weeklyHours?,
  taskId?, placeholderLabel?, placeholderSkills?: {skillName, proficiency}[] }`; `kind` is
  `leave | weeklyCapacity | addMember | addPlaceholder | removeMember | pin | unpin`; leave has
  exactly one of weeks/hours.
- `WhatIfPreviewResponse { basedOnVersionId, basedOnVersionNumber, changes:
  WhatIfChangeResponse[], questions: WhatIfQuestionResponse[], hasUnrecognisedText, canApply,
  impact: WhatIfImpactResponse | null }`. `canApply` = ≥ 1 change, all `ready`, no questions.
- `WhatIfChangeResponse { index, kind, status: ready|rejected|needsChoice, request:
  WhatIfChangeRequest, memberId?, memberName?, mentionedName?, taskId?, taskTitle?,
  taskMention?, leaveWeeks?, leaveHours?, fromWeeklyHours?, toWeeklyHours?, placeholderLabel?,
  placeholderSkills?, rejectionReason? }`.
- `rejectionReason`: UnknownPerson, UnknownTask, NotOnPlan, AlreadyOnPlan, MemberNotQualified,
  ExceedsAvailableHours, LeaveLongerThanProject, CapacityOutOfRange, TaskNotPinned, PinUnchanged,
  ConflictingChanges, MissingDetail.
- `WhatIfQuestionResponse { changeIndex, mentionedName, options: { memberId, name, weeklyHours,
  skills: string[], onPlan }[] }`.
- `WhatIfImpactResponse { memberHours: { memberId, memberName, isPlaceholder, fromHours, toHours
  }[], newlyUnassignedTasks: { taskId, title, reason }[] }` (`reason` = `UnassignedReason`).
- `PlanVersionSummaryResponse` + `whatIfChanges: WhatIfChangeSummary[]` (`{ kind, memberId?,
  memberName?, taskId?, leaveWeeks?, leaveHours?, fromWeeklyHours?, toWeeklyHours?,
  placeholderLabel? }`); `PlanVersionResponse` + `placeholders: { memberId, label,
  weeklyCapacity, skills }[]`.

### 3.3 Endpoints (group `/api/projects/{projectId}/plan-versions/{versionId}/what-if`)

| Route | 2xx | Errors |
|---|---|---|
| `POST parse` (`WhatIfMessageRequest`) | 200 preview | 400 validation; 404; 409 `WhatIf.VersionNotCurrent`; 503 `WhatIf.LlmNotConfigured`/`LlmUnavailable`/`InvalidModelResponse` |
| `POST check` (`WhatIfChangesRequest`) no LLM | 200 preview | 400; 404; 409 `WhatIf.VersionNotCurrent` |
| `POST apply` (`WhatIfChangesRequest`, filter query as 7a) | 201 `PlanVersionResponse` | 400 validation or `WhatIf.ChangesRejected` (`rejected` extension: change responses); 404; 409 `WhatIf.PreviewStale` |

### 3.4 Angular models (`features/plan/models/what-if.ts`)

Interfaces mirror §3.2 one to one (`WhatIfChangeRequest`, `WhatIfPreview`, `WhatIfChange`,
`WhatIfQuestion`, `WhatIfImpact`, string-literal unions for `kind`, `status`,
`rejectionReason`). `PlanVersionSummary.whatIfChanges` and `PlanVersion.placeholders` added.

### 3.5 Checking rules (C#, unit tested)

- Leave hours = weeks × the member's base-version weekly capacity (AC1: 2 × 40 = 80); added to
  `LeaveHours`; total leave ≤ capacity × `ProjectWeeks` else `LeaveLongerThanProject`.
- Weekly hours via `WeeklyCapacity.Create`, else `CapacityOutOfRange`.
- AddMember: pool member not on the plan (else `AlreadyOnPlan`), copied from
  `IResourcePoolSource` (today's pool; the pool is never written). AddPlaceholder: new MemberId,
  skills through `ISkillNameNormaliser`, seniority junior 2 / mid 3 / senior 4 unless a level is
  given (default 3), capacity required (`MissingDetail`).
- RemoveMember: row and their pins dropped; the allocator reassigns or leaves tasks unassigned
  with its reason (AC6). Placeholders can be removed too.
- Pin/Unpin: task must exist (`UnknownTask`), member on the plan after this message's changes;
  pins to a placeholder made in the same message are refused (`ConflictingChanges`); the dry run
  rejects unqualified or over-capacity pins (AC7; Day 5 reasons).
- Two changes on the same person or task → both `ConflictingChanges`.

## 4. Flow

Main (AC1, AC2):
1. Angular `POST parse`. `ParseWhatIfHandler` loads the version; 409 unless latest.
2. Builds `WhatIfParseRequest` (plan and pool display names, task IDs and titles) → parser.
3. Maps the outcome; resolves names; `WhatIfPreviewBuilder` checks, edits a copy, dry-runs and
   returns the preview. Nothing is saved (AC1, AC3: Discard is client-only).
4. Apply: `ApplyWhatIfHandler` refuses with `PreviewStale` unless `versionId` is the latest,
   re-runs the checker on the requests (no LLM), edits content, then
   `NextPlanVersionWriter.SaveContentAsync(basedOn, content, (b, now) =>
   b.CreateNextWithWhatIf(changes, now), filter)`; the writer allocates and the race returns
   `PreviewStale`. 201 with version N+1.

Failure (AC4): two "Rahul"s → change `needsChoice` + question, `canApply` false; the user picks →
`POST check` with the requests and that `memberId` → ready preview.

## 5. UX

See [docs/ux/what-if-chat.md](../ux/what-if-chat.md): journey, error table, dialog wireframe,
states (empty, sending, applying, error, populated, stale), focus order, below-600 px layout, copy
per rejection reason. New design-system item: icon `message-square` only; no new tokens.

## 6. Tests

- **Domain.Tests**: each `WhatIfChange` factory guards; `CreateNextWithWhatIf` numbering and
  origin; origin rule with the new flag; empty list rejected.
- **Agents.Tests** (fake LLM): valid JSON → changes; each verifier rule → `InvalidModelResponse`;
  hostile output (unknown kind, invented task ID, 11 changes, long label, prose, an instruction
  in the message echoed back) → `InvalidModelResponse`; message and roster appear only inside
  the delimited blocks; no tools offered; not configured / unavailable outcomes.
- **Application.Tests**: resolver (full name, first name, case, two matches, none, pool-only
  member); every §3.5 rule and each `rejectionReason`; leave 2 weeks × 40 = 80 (AC1); placeholder
  assignable and pool untouched (AC5); remove reallocates or flags (AC6); pin unqualified and over
  capacity rejected (AC7); no changes / unknown name (AC8); each LLM outcome → 503 code (AC9);
  parse and apply on a non-latest version (AC10); apply re-check rejects a now-invalid change;
  presenter labels and `whatIfChanges`.
- **Infrastructure.Tests** (database): `WhatIfChanges` and `Placeholders` round-trip; old rows
  read as empty.
- **Api.Tests**: three routes, status codes and ProblemDetails codes; apply → version N+1 listed
  with its change set (AC2); discard path creates nothing (AC3).
- **web (Vitest)**: store (parse, choose, apply, discard, stale, errors); preview renders each
  kind, status word, Apply only when `canApply`; question options; dialog focus moves; button
  hidden in read-only view; Versions dialog "Made by" phrase.

## 7. Work breakdown (one developer brief; each step ships its tests)

1. [developer · add-domain-model] `WhatIfChange`, kind enum, origin, `CreateNextWithWhatIf`,
   origin rule.
2. [developer · add-persistence] `WhatIfChanges` column + migration
   `AddPlanVersionWhatIfChanges`; `PlanContent.Placeholders` in the content JSON.
3. [developer · add-maf-agent] Abstractions `WhatIf/` types, `WhatIfParser` facade, verifier,
   options, DI; [developer · write-agent-prompt] `Prompts/WhatIfParser.md`;
   [developer · test-agents-with-fake-llm] parser tests.
4. [developer · add-use-case] `Helpers/WhatIf/` (resolver, checker, editor, impact, builder), the
   three handlers, `WhatIfErrors`, presenter changes.
5. [developer · add-api-endpoint] `WhatIfEndpoints` and ProblemDetails mapping.
6. [developer · write-backend-tests] AC1 to AC10 integration coverage, gaps from steps 1 to 5.
7. [developer · build-ui-component] `what-if-preview`, `what-if-question`, `what-if-dialog`;
   icon `message-square`.
8. [developer · add-signal-store] `WhatIfStore` (session log, preview, busy, errors).
9. [developer · add-angular-feature] models, API service, button and dialog in `plan-tab-page`,
   placeholder tag on the Plan tab, Versions "Made by" phrase. (7 to 9 may start after §3.)
10. [developer · write-frontend-tests] specs above and the layout audit.
11. [developer · update-codebase-tour] tour entry, ADR index status, `docs/architecture.md` (What-If
    built), Agents README (`IWhatIfParser` no longer planned).

AC map: AC1 3,4 · AC2 1,2,4,5 · AC3 8 · AC4 4,7 · AC5 2,4 · AC6 4 · AC7 4 · AC8 3,4,7 · AC9 3,4 ·
AC10 4,5,9.

## 8. Risks and open questions

Decided at gate 1 (user, 2026-12-07): all five as planned.
1. Seniority → proficiency: junior 2, mid 3, senior 4, default 3.
2. Leave and a capacity change for the same person in one message are `ConflictingChanges`.
3. Leave only in weeks or hours; "3 days" becomes `MissingDetail`.
4. A What-If pin that fails is rejected (AC7); Day 5 manual pins keep their behaviour.
5. The preview keeps the "Effect" block (UX §7).

Risks: model quality on names (mitigated: names copied verbatim, resolved in C#); the preview
grows the dry-run cost (one allocation, already sub-second); names go to the LLM (NFR-6, stated
in the dialog intro).

## 9. ADRs written

- [docs/adr/0044-what-if-changes-parsed-by-a-facade-checked-and-applied-in-csharp.md](../adr/0044-what-if-changes-parsed-by-a-facade-checked-and-applied-in-csharp.md)
  (Proposed)
