# Plan: Day 7a, plan versions (list, compare, undo)

Status: draft for gate 1, 2026-12-07. Roadmap Day 7, FR-15. UX:
[plan-hierarchy.md, Day 7a](../ux/plan-hierarchy.md#day-7a-plan-versions). Decision:
[ADR 0043](../adr/0043-linear-plan-version-history-with-restore-as-a-frozen-copy.md). No LLM work.

## 1. Goal

A delivery manager sees every version of the plan, compares two of them (tasks that moved, hours
per person, gaps and risks added and removed) and restores an earlier one. Restoring saves a new
current version with the earlier content, so history stays linear and nothing is lost. Older
versions are read-only. Covers AC1 to AC7. Day 7b (What-If chat) later saves its changes through
the same writer this plan prepares; nothing of 7b is built here.

## 2. Design

- **ReqMapper.Domain**
  - `PlanVersionOrigin` enum: `PlanningRun`, `EstimateEdit`, `PinChange`, `AppliedSuggestion`,
    `Restore`.
  - `RestoredFrom(PlanVersionId VersionId, int Number)` record: which version a restore copied.
  - `PlanVersion.RestoredFrom` (nullable) and `PlanVersion.Origin` (computed: `RestoredFrom` set →
    Restore; `AppliedSuggestionId` → AppliedSuggestion; `PinChanges` → PinChange;
    `EstimateChange` → EstimateEdit; else PlanningRun).
  - `PlanVersion.CreateRestoredFrom(PlanVersion source, DateTimeOffset now)` on the current
    version: next number, `BasedOnVersionId` = this, guards same project and owner and
    `source.Id != Id`.
- **ReqMapper.Application.Contracts**
  - `IPlanVersionRepository.ListAsync(ProjectId, CancellationToken)`: versions newest first,
    without the content columns. Compare calls the existing `FindAsync` twice.
- **ReqMapper.Application**
  - `Helpers/Plans/NextPlanVersionWriter`: split `SaveContentAsync(basedOn, content,
    createVersion, filter)` out of `SaveAsync`. `SaveAsync` allocates, then calls it. Restore calls
    it directly with the source content: no allocation (ADR 0043). This is the 7b plug-in point.
  - `Helpers/Plans/PlanVersionComparer`: pure; takes two `PlanContent` values plus their
    `RiskFindings` and returns task changes, member hours and risks added and removed. Risks are
    matched on kind + subject (task ID, member ID, skill key + member ID), never on `findingId`,
    which differs per version.
  - `Services/Plans/ListPlanVersions`, `ComparePlanVersions`, `RestorePlanVersion`: one public
    method each, `Result<T>`.
  - `PlanVersionPresenter`: adds `IsCurrent`, `Origin`, `RestoredFromVersionNumber` to
    `PlanVersionResponse`; `IsCurrent` comes from the latest number.
  - `PlanVersionErrors`: `RestoreCurrentVersion`, `CompareSameVersion`.
- **ReqMapper.Infrastructure**
  - `PlanVersionConfiguration`: `RestoredFrom` as a nullable `jsonb` column, like `PinChanges`.
    Migration `AddPlanVersionRestoredFrom`.
  - `ListAsync` projects the entity columns only (the content jsonb is large).
- **ReqMapper.Api**: three routes in `PlanVersionEndpoints` (§3).
- **ReqMapper.Agents.\***: no change.
- **src/web** (`features/projects`)
  - `PlanVersionsStore` (list, compare, restore), API methods, models.
  - Components `plan-versions-dialog`, `plan-version-comparison`, `read-only-version-banner`.
  - `plan-tab-page`: Versions button, `?version` query parameter, read-only mode.
  - `shared/`: `ConfirmDialog.confirmVariant`, icon `history`.

**Patterns.** The writer is reused (one place makes a version). The comparer is a pure helper
in `Helpers/Plans/` (ADR 0038): it has one use and is easy to test without a database. No new
port beyond `ListAsync`.

**AC4, edits on an older version.** Every edit already passes the version it is based on, and
the writer rejects it unless the next number is `basedOn.Number + 1`. An older version therefore
already gets `Plans.VersionStale` (409, "The plan has changed since you opened it. Reload it and
try again."). We keep that error and add tests per edit route rather than a second check.

**AC7.** Restore copies the frozen `PlanContent`, pool and policy included; it never re-allocates
(ADR 0043). A removed person shows as "Former member" with the old hours.

## 3. Contracts

**Domain**

```csharp
public enum PlanVersionOrigin { PlanningRun, EstimateEdit, PinChange, AppliedSuggestion, Restore }
public sealed record RestoredFrom(PlanVersionId VersionId, int Number);
public PlanVersion CreateRestoredFrom(PlanVersion source, DateTimeOffset now);
```

**Port**

```csharp
Task<IReadOnlyList<PlanVersion>> ListAsync(ProjectId projectId, CancellationToken cancellationToken);
```

**Writer** (Application, internal to the app)

```csharp
Task<Result<PlanVersionResponse>> SaveContentAsync(StoredPlanVersion basedOn, PlanContent content,
    Func<PlanVersion> createVersion, PlanFilter filter, CancellationToken cancellationToken);
```

**DTOs** (Application `Models/Plans/`; JSON camelCase; enums as strings)

| Record | Fields |
|---|---|
| `PlanVersionListResponse` | `Versions: PlanVersionSummaryResponse[]` (newest first) |
| `PlanVersionSummaryResponse` | `VersionId: Guid`, `Number: int`, `CreatedAt: DateTimeOffset`, `Origin: PlanVersionOrigin`, `IsCurrent: bool`, `BasedOnVersionNumber: int?`, `RestoredFromVersionNumber: int?`, `EstimateChange: EstimateChangeResponse?`, `PinChangeCount: int`, `AppliedSuggestionId: string?` |
| `PlanVersionComparisonResponse` | `FromVersionId`, `FromNumber`, `ToVersionId`, `ToNumber`, `Tasks: TaskChangeResponse[]`, `Members: MemberHoursComparisonResponse[]`, `RisksAdded: RiskChangeResponse[]`, `RisksRemoved: RiskChangeResponse[]` |
| `TaskChangeResponse` | `TaskId: string`, `Title: string`, `FromEstimatedHours: decimal`, `ToEstimatedHours: decimal`, `FromAssignments: TaskAssignmentResponse[]`, `ToAssignments: TaskAssignmentResponse[]` |
| `MemberHoursComparisonResponse` | `MemberId: Guid`, `MemberName: string?`, `FromAssignedHours: decimal`, `ToAssignedHours: decimal`, `DifferenceHours: decimal` |
| `RiskChangeResponse` | `Kind: string` (`unassignable`, `overloaded`, `busFactor`, `bottleneck`), `TaskId: string?`, `TaskTitle: string?`, `MemberId: Guid?`, `MemberName: string?`, `SkillName: string?` |

`PlanVersionResponse` gains `IsCurrent: bool`, `Origin: PlanVersionOrigin`,
`RestoredFromVersionNumber: int?`.

Comparer rules (C#, tested): a task is listed when its estimate or its assignments (member and
hours) differ, or it exists in one version only (missing side: hours 0, no assignments). Members
are the union of both pools, listed when either side has hours, ordered by the absolute
difference, then name. `DifferenceHours = To − From`. Names: live lookup, null when removed.

**Endpoints** (group `/api/projects/{projectId}/plan-versions`)

| Route | Success | Errors |
|---|---|---|
| `GET /` | 200 `PlanVersionListResponse`; empty list when there is no plan | 404 `Projects.NotFound` |
| `GET /compare?from={id}&to={id}` | 200 `PlanVersionComparisonResponse` | 400 `Plans.CompareSameVersion` "Choose two different versions to compare."; 400 validation when a parameter is missing; 404 project or either version not found (also another project's version) |
| `POST /{versionId}/restore` body `{ currentVersionId }`, filter query as other edits | 201 `PlanVersionResponse` (the new version), `Location` = `/{newId}` | 400 `Plans.RestoreCurrentVersion` "Version {n} is already the current version."; 409 `Plans.VersionStale` when `currentVersionId` is not the latest; 404 project or version |

`currentVersionId` makes a restore from a stale screen fail like every other edit. Ownership
uses the owner query filter, so other users' data is 404 (ADR 0012).

**Angular models** (`models/plan-version.model.ts`): interfaces mirroring every record above,
`PlanVersionOrigin` as a string union; `PlanVersion` gains `isCurrent`, `origin`,
`restoredFromVersionNumber`.

## 4. Flow

Restore v1 while v3 is current:

1. `POST /plan-versions/{v1}/restore { currentVersionId: v3 }`.
2. `RestorePlanVersion` loads v1 (`FindAsync`), 404 if missing; loads the latest; v1 is latest →
   400 `RestoreCurrentVersion`.
3. `writer.FindAsync(v3)`; `SaveContentAsync(basedOn: v3, content: v1.Content,
   createVersion: () => v3.Version.CreateRestoredFrom(v1.Version, now))`.
4. Writer checks next number = 4, else 409; applies risk policy; `TryAddAsync` (false → 409);
   presents v4 with `IsCurrent = true`.
5. UI: store reloads the list and the plan, drops `?version`, announces "Version 4 is now
   current, restored from version 1."

Failure: another tab saved v4 first → `NextNumberAsync` returns 5 → 409 VersionStale → the
dialog shows the message with Reload.

Compare: load both (`FindAsync`), 404 if either is missing; same id → 400; `PlanRiskFinder.Find`
on each; `PlanVersionComparer.Compare`; presenter resolves names.

## 5. UX

Spec: [plan-hierarchy.md, Day 7a](../ux/plan-hierarchy.md#day-7a-plan-versions) (D7.1 journey,
D7.3 versions dialog, D7.4 comparison, D7.5 read-only view, D7.6 restore confirmation, D7.7
states, D7.8 keyboard, D7.10 checklist). Summary:

- Summary row: "Version {number}" + "Current"/"Read-only" tag + quiet **Versions** button.
- Versions dialog (lg): compare form, then the versions table (View, Restore).
- Comparison: child dialog with three sections; all numbers from the API.
- Read-only: `?version={id}`; banner with Back and Restore; edit, pin, Suggestions and Start new
  run are not offered; no model request is sent for an older version.
- Restore confirmation: `ConfirmDialog` with `confirmVariant="primary"` (nothing is deleted).
- Design system: `confirmVariant` and icon `history`; no new tokens.

## 6. Tests

- **Domain.Tests**: `Origin` for each factory; `CreateRestoredFrom` sets number, based-on,
  `RestoredFrom`; rejects another project's version and itself.
- **Application.Tests**
  - `PlanVersionComparer`: moved task, re-estimated task, split task, added and removed task,
    member only in one pool, zero difference not listed, risk added and removed matched by
    subject (different finding ids), identical contents give empty lists.
  - `RestorePlanVersion`: content equals the source (tasks, allocation, pins, pool, policy);
    the allocator is not called; current version → 400; stale `currentVersionId` → 409; missing
    → 404; restoring the latest restored version again works (v4 from v1, then v5 from v2).
  - `ComparePlanVersions`: same id → 400; one missing → 404; former member name null.
  - `ListPlanVersions`: newest first, `IsCurrent` only on the latest, empty list without a plan.
  - Writer: `SaveAsync` still allocates (existing tests stay green).
- **Infrastructure.Tests** (PostgreSQL): `RestoredFrom` round-trips; `ListAsync` order and
  owner filter; migration applies.
- **Api.Tests**: the three routes, status codes and ProblemDetails above; another owner's
  project → 404; a version id from another project → 404 (AC6); estimate, pin and apply on v1
  while v3 is current → 409 (AC4); restore when only v1 exists → 400 (AC5).
- **web (Vitest)**: store (list, compare, restore success and 409), each component's states and
  copy from D7.7, read-only mode hides edit, pin, Suggestions and Start new run and sends no
  commentary or risk-review POST, `ConfirmDialog` variant, focus return after restore.

## 7. Work breakdown

One developer brief, in this order; each step ships its tests.

1. [developer · add-domain-model] `PlanVersionOrigin`, `RestoredFrom`, `PlanVersion.Origin`,
   `CreateRestoredFrom`, new `PlanVersionErrors`. AC1, AC3, AC5.
2. [developer · add-persistence] `RestoredFrom` column + migration, `ListAsync`. AC1, AC3, AC6.
3. [developer · add-use-case] writer split (`SaveContentAsync`), `PlanVersionComparer`,
   `ListPlanVersions`, `ComparePlanVersions`, `RestorePlanVersion`, presenter fields. AC1–AC5, AC7.
4. [developer · add-api-endpoint] three routes, ProblemDetails mapping, AC4 edit tests. AC1–AC6.
5. [developer · write-backend-tests] fill gaps in §6, especially comparer edge cases and AC6.
6. [developer · build-ui-component] `ConfirmDialog.confirmVariant`, icon `history`,
   `plan-versions-dialog`, `plan-version-comparison`, `read-only-version-banner`.
7. [developer · add-signal-store] `PlanVersionsStore`; `PlanStore` loads a version by id and
   skips commentary and risk-review requests when not current.
8. [developer · add-angular-feature] wire the Plan tab: Versions button, `?version`, read-only
   mode, restore flow, focus and announcements. Steps 6–8 can start after §3 is accepted.
9. [developer · write-frontend-tests] states, keyboard and read-only checks from D7.10.
10. [developer · update-codebase-tour] ADR 0043 in the index, the comparer and the restore use
    case in the tour; `docs/architecture.md` drops the replan workflow mention if present.

AC map: AC1 → 1, 2, 3, 6–8; AC2 → 3, 6; AC3 → 1, 3, 8; AC4 → 4, 7, 8; AC5 → 1, 3, 6; AC6 → 2, 4;
AC7 → 3 (ADR 0043).

## 8. Risks and open questions (gate 1)

1. **AC7, frozen copy** (ADR 0043): restore copies the team, hours and pins as they were; it
   never re-allocates against today's pool. A removed person shows as "Former member". Confirm.
2. Restore does not copy commentary or the risk review; they are written on demand for the new
   version (ADR 0039/0042). Confirm.
3. The read-only view sends no model request; an old version without stored explanations shows
   "Explanations are written for the current version." Confirm.
4. AC4 reuses `Plans.VersionStale` (409) for edits on an older version instead of a new error
   code. The message asks to reload, which leads to the current version. Confirm.
5. ADR 0043 removes ADR 0014's planned replan workflow. `.claude/rules/agents-contracts.md` and
   `app-layers.md` still name `IReplanningService`; a `devex-engineer` follow-up should update them
   (I cannot edit `.claude/`).
6. Risk: the Infrastructure list must not load the content jsonb; a test asserts the query shape
   or at least the order and count.

## 9. ADRs written

- [docs/adr/0043-linear-plan-version-history-with-restore-as-a-frozen-copy.md](../adr/0043-linear-plan-version-history-with-restore-as-a-frozen-copy.md)
  (Proposed; supersedes ADR 0014 in part).
