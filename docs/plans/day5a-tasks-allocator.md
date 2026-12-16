# Plan: Task breakdown, capacity allocation and plan version 1 (backlog 5a)

Branch `feat/day5-allocator`, on 4c ([day4-architect-checkpoint](day4-architect-checkpoint.md)).
Builds [agentic-architecture](agentic-architecture.md) §10 steps 9 and 11 without the Resource
Matcher, suggestions or pins (Day 5b). The allocation rule is §4.3 of that plan, unchanged. The
code wins where 4c differs. No new package, project or cross-layer reference, so no ADR; departures
are in §8.

**Superseded layout: see [ADR 0038](../adr/0038-application-contracts-project-and-category-feature-layout.md).**
The Application paths below are as built. Since then `IPlanVersionRepository` is in Contracts
`Repositories/Plans/`, `PlanContent` and `StoredPlanVersion` in Contracts `Models/Plans/`, the handlers
in Application `Services/Plans/` and `Services/Planning/`, and `PlanVersionPresenter` in `Helpers/Plans/`.

## 1. Goal

After the user approves the blueprint, the same run continues: the Task Decomposer proposes
technical tasks (skill, proficiency, hours, dependencies), C# verifies them, and C# allocates them
to the pool within capacity. The run ends as **Plan ready** with plan version 1. The user sees
tasks, assignments and per-person utilisation, edits an estimate inline, and gets a new version
whose allocation C# recomputed without any model call. ACs 1-6.

## 2. Design

**Agents.Abstractions**
- `Planning/`: `PlanTask`, `AllocationResult` (+ `Assignment`, `UnassignedTask`, `MemberLoad`,
  `UnassignedReason`), `PlanProposal`, `PlanProposed` (new `PlanningUpdate`), `AllocationPolicy`;
  `StartPlanning` gains `Policy`; stages `DecomposingTasks`, `AllocatingCapacity`;
  `FailureCode.TasksInvalid`.
- `Matching/`: `MemberId`, `MemberAvailability`, `PoolAvailability`; `IResourcePoolSource` gains
  `GetAvailabilityAsync`.
- `Allocation/IPlanAllocator`: on-demand pure facade (ADR 0023, like `ISkillHolderCounter`).

**Agents**
- `Allocation/`: `AvailableHoursCalculator` (FR-12 formula), `CapacityAllocator` (§4.3 steps 1,
  3-6; no pins yet), `PlanAllocator` (facade over both, validates the request).
- `Tasks/`: `TaskGraphValidator` (unique keys, known deps, cycles), `SkillVocabulary` (blueprint
  keys + pool keys), `TaskBreakdownVerifier` (§4 rules, assigns `T1..Tn`).
- `Tools/ListSkillVocabularyTool`, `Tools/ValidateTaskGraphTool` (plan §5.2).
- `Agents/TaskDecomposer/`: `TaskBreakdownProposal` (LLM record), `TaskDecomposerStep` (blueprint
  and digest in JSON-escaped delimited blocks); `Prompts/TaskDecomposer.md`.
- Executors: `TaskDecomposerExecutor` (step, verifier, one repair round, then `TaskBreakdown` or
  failure), `CapacityAllocatorExecutor` (availability via the port, allocator, yields
  `PlanProposed`). `BlueprintDecisionExecutor` also sends the approved blueprint on.
  `RunFailureRequest` gains `TaskInput`. `RunContext` gains `ProjectWeeks`, `Policy`;
  `EvidenceReducerExecutor` keeps the digest in shared state for the decomposer after the pause.
- `PlanningWorkflowFactory` graph v3, `PlanningTopology.Version = 3`; facade maps `PlanProposed`.

**Domain** (`Planning/`): `PlanningRunStatus.PlanReady`; stages `DecomposingTasks`,
`AllocatingCapacity`; `PlanningRun.CompletePlan(now)` (Running -> PlanReady). `ApproveBlueprint`
is removed (topology-3 runs stay Running after approval); `BlueprintApproved` stays for 4c rows.
`PlanVersion` entity (`PlanVersionId`, `OwnerId`, `ProjectId`, `RunId`, `Number`, `CreatedAt`,
`BasedOnVersionId?`, `EstimateChange?`), factories `CreateFirst` and `CreateNext(change, now)`;
`EstimateChange(TaskId, FromHours, ToHours)`; `PlanVersionErrors`.

**Application** (`Plans/` as built; moved by ADR 0038, see the note above): `PlanContent` (library records: blueprint, tasks, allocation, pool,
policy, weeks) stored beside the entity, like `StoredBlueprint`. Port `IPlanVersionRepository`.
Queries `GetLatestPlanVersion`, `GetPlanVersion`; command `ChangeTaskEstimate` + validator;
`PlanVersionPresenter` (names from `ITeamMemberRepository`; utilisation = assigned / available,
computed here, not in Angular). `AllocationPolicySettings` (host config). `RunPlanningJob`: on
`BlueprintApproved` stores the approved blueprint at once (idempotent), run stays Running; on
`PlanProposed` remembers it; after the stream: `CompletePlan`, add v1, delete checkpoints, one
transaction (`SaveFinishedRunAsync`), publish.

**Infrastructure**: table `PlanVersions(Id PK, OwnerId, ProjectId FK cascade, RunId FK cascade
(review decision, §8), Number, CreatedAt, BasedOnVersionId null, EstimateChange jsonb null, Content jsonb)`, unique
`(ProjectId, Number)`, owner-filtered; migration `AddPlanVersions`; `PlanVersionRepository` (`Infrastructure/Persistence/Repositories/PlanVersionRepository.cs`)
(`TryAddAsync` false on the unique index); `EfResourcePoolSource.GetAvailabilityAsync` (leave 0,
§7); `Planning:Allocation` options with `ValidateOnStart`.

**Api**: `Endpoints/Plans/PlanVersionEndpoints` (§3.2).

**src/web** (`features/projects`): `plan.model`, `plan-api.service`, `plan.store` (signal store),
`task-breakdown` (table, inline estimate editor), `utilisation-summary`; the run panel shows them
on `PlanReady` instead of the Day 5 note.

Patterns: Facade (`IPlanAllocator`), Policy (`AllocationPolicy`), Adapter, Presenter.

## 3. Contracts

### 3.1 Library

```csharp
public interface IPlanAllocator { AllocationResult Allocate(AllocationRequest request); } // ArgumentException on invalid input
public sealed record AllocationRequest(IReadOnlyList<PlanTask> Tasks, PoolAvailability Pool, AllocationPolicy Policy, int ProjectWeeks);
public sealed record AllocationPolicy(decimal CapacityCeiling, decimal MinimumSplitHours, decimal MaxTaskHours);
public readonly record struct MemberId(Guid Value);
public sealed record MemberAvailability(MemberId MemberId, IReadOnlyList<SkillLevel> Skills, decimal WeeklyCapacity, decimal LeaveHours);
public sealed record PoolAvailability(IReadOnlyList<MemberAvailability> Members, IReadOnlyList<ConfirmedAliasGroup> AliasGroups);
// IResourcePoolSource adds: ValueTask<PoolAvailability> GetAvailabilityAsync(CancellationToken cancellationToken);
public sealed record PlanTask(string TaskId, string Title, string Layer, string SkillName, string SkillKey,
    int MinimumProficiency, decimal EstimatedHours, IReadOnlyList<string> DependsOn);
public sealed record AllocationResult(IReadOnlyList<Assignment> Assignments, IReadOnlyList<UnassignedTask> Unassigned, IReadOnlyList<MemberLoad> Loads);
public sealed record Assignment(string TaskId, MemberId MemberId, decimal Hours);
public sealed record UnassignedTask(string TaskId, UnassignedReason Reason); // NoQualifiedMember | InsufficientCapacity (pin reasons in 5b)
public sealed record MemberLoad(MemberId MemberId, decimal AvailableHours, decimal AssignedHours);
public sealed record PlanProposal(TechBlueprint Blueprint, IReadOnlyList<PlanTask> Tasks, AllocationResult Allocation,
    PoolAvailability Pool, AllocationPolicy Policy, int ProjectWeeks);
public sealed record PlanProposed(PlanProposal Proposal) : PlanningUpdate;
// StartPlanning(RunId, Project, ProjectWeeks, MapParallelism, AllocationPolicy Policy)
```

`AllocationReview` and risk parts of plan §3.2 join `PlanProposal` in 5b/Day 6 (additive).
Internal: `TaskBreakdownProposal(Tasks[{TaskKey, Title, Layer, SkillName, MinimumProficiency,
EstimatedHours, DependsOn[]}])`, `TaskBreakdownRequest(Blueprint, Digest)`,
`TaskBreakdown(Blueprint, Tasks)`.

### 3.2 HTTP

Base `/api/projects/{projectId}`; errors are ProblemDetails with `code`.

| Route | Result |
|---|---|
| `GET /planning-runs/{runId}` (exists) | `status` adds `PlanReady`, `stage` adds `DecomposingTasks`, `AllocatingCapacity` |
| `GET /plan-versions/latest` | `200 PlanVersionResponse`; `404 Plans.NoPlanYet` |
| `GET /plan-versions/{versionId}` | `200 PlanVersionResponse`; `404 Plans.VersionNotFound` |
| `POST /plan-versions/{versionId}/estimate-changes` | `201 PlanVersionResponse` + `Location` of the new version; `400` validation problem (field errors; no `code`, see below); `404`; `409 Plans.VersionStale` (not the latest, or lost race) |

```jsonc
// PlanVersionResponse
{ "versionId": "guid", "number": 2, "runId": "guid", "createdAt": "iso", "projectWeeks": 8,
  "basedOnVersionId": "guid" | null, "basedOnVersionNumber": 1 | null,   // both null for v1
  "estimateChange": { "taskId": "T3", "fromHours": 40, "toHours": 24 } | null,
  "policy": { "capacityCeiling": 0.8, "minimumSplitHours": 4, "maxTaskHours": 400 },
  "tasks": [ { "taskId": "T1", "title": "…", "layer": "Frontend", "skillName": "Angular",
    "minimumProficiency": 3, "estimatedHours": 40, "dependsOn": ["T0"],
    "assignments": [ { "memberId": "guid", "memberName": "Asha" | null, "hours": 24 } ],
    "unassignedReason": "NoQualifiedMember|InsufficientCapacity" | null } ],
  "members": [ { "memberId": "guid", "memberName": "Asha" | null, "weeklyCapacity": 40,
    "leaveHours": 0, "availableHours": 256, "assignedHours": 200, "utilisationPercent": 78.1 | null } ],
  "totals": { "estimatedHours": 420, "assignedHours": 380, "unassignedHours": 40, "unassignedTaskCount": 1 } }
// EstimateChangeRequest
{ "taskId": "T3", "estimatedHours": 24 }
```

Rules and client behaviour:
- Validation (400): `estimatedHours` > 0, <= `MaxTaskHours`, at most 2 decimals; task exists.
- `memberName` is null for a member deleted since (UI: "Former member").
- `utilisationPercent` is null when `availableHours` is 0 (no division by zero; UI shows "n/a");
  otherwise rounded to one decimal for display only. Hours are never rounded.
- `basedOnVersionNumber` is set by the presenter, so the UI can say "based on v1" without a lookup.
- `dependsOn` stays task IDs; the UI resolves them to titles from the same response's `tasks`.
- A task is **split** when it has more than one assignment; there is no flag.
- On `409` or `404` from an estimate change the client reloads `GET plan-versions/latest` and
  shows the current version. No contract change.
- **Known deviation (code review):** validation `400`s are `HttpValidationProblemDetails` with
  per-field `errors` and no top-level `code`
  ([ResultHttpMapping](../../src/App/PlanForge.Api/Http/ResultHttpMapping.cs)), so
  `Plans.EstimateOutOfRange` and other validation codes never reach the client. The client shows
  the server's 400 message for the field. `404` and `409` keep their `code`. Adding codes to
  validation problems would change the shared mapping for every endpoint and is out of scope.
- **Client validation (review, UX-approved):** the inline editor checks only that the value parses
  as a number; the range, decimals and task rules come from the API's 400.

**SSE**: unchanged shape; the stream closes after `PlanReady` too.

**Angular** (`plan.model.ts`): `PlanVersion`, `PlanTask`, `TaskAssignment`, `MemberUtilisation`,
`PlanTotals`, `AllocationPolicy`, `EstimateChange`, union `UnassignedReason`, mirroring the JSON
(nullable fields as `| null`); `planning.model.ts` adds `PlanReady` and the two stages.

### 3.3 Configuration (host)

`"Planning": { "Allocation": { "CapacityCeiling": 0.8, "MinimumSplitHours": 4, "MaxTaskHours": 400 } }`,
validated on start (ceiling in (0, 1], split > 0, max > 2 x split). The run captures it in
`StartPlanning`; each version stores its policy, so a recompute is reproducible after config changes.

## 4. Flow

**Graph v3**: v2 plus `decision -> decomposer -> allocator`; `decomposer -> failure`;
`failure -> batcher | architect | decomposer`.

**Main scenario**
1. Approval as in 4c step 5-6; the applier yields `BlueprintApproved` and sends
   `TaskBreakdownRequest(blueprint, digest)`. The job stores the blueprint; run stays Running.
2. Decomposer: progress `DecomposingTasks`, agent with the two tools, verifier. Rules: 1-60
   tasks; title 1-200 chars; unique keys; layer in the blueprint; skill normalised and in the
   vocabulary; proficiency 1-5; hours > 0, <= `MaxTaskHours`, <= 2 decimals; deps known; acyclic.
   C# assigns `T1..Tn` in proposal order and rewrites deps. Failures go back once as a repair
   with the error list (AC5).
3. Allocator: progress `AllocatingCapacity`, `GetAvailabilityAsync`, `PlanAllocator`, yields
   `PlanProposed`; the stream ends after the checkpoint.
4. Job: `CompletePlan`, `PlanVersion.CreateFirst` (number = project max + 1) + `PlanContent`,
   delete checkpoints, save, publish `PlanReady`.
5. UI loads `GET plan-versions/latest`. Edit: `ChangeTaskEstimate` validates, loads content,
   replaces the task's hours, calls `IPlanAllocator` with the stored pool and policy, adds
   `CreateNext`, `TryAddAsync` (409 on race), returns `201` (AC4).

**Failure**: decomposer output still invalid after repair (or garbled JSON) ->
`RunFailed(DecomposingTasks, TasksInvalid)` with a retry offer; Retry re-runs only the decomposer
with a fresh repair budget (plan §4.5). A restart during steps 2-3 resumes Running runs from the
latest checkpoint (AC6). Topology-2 runs paused at review fail resume/retry with
`CheckpointNotResumable` ("start a new run"), as designed in 4c.

**Existing `BlueprintApproved` runs** (4c, checkpoints deleted): not continued. UI: "This run was
approved before task planning was available. Start a new run to get tasks."

**Allocator invariants** (AC2, AC3): available = (weekly x weeks - leave) x ceiling, floored at 0;
no member's assigned hours exceed available; every task is fully assigned or wholly unassigned;
portions >= `MinimumSplitHours`; specialists first; output independent of input order.

## 5. Tests (fake `IChatClient`; tests ship with each step)

- **Agents (pure)**: plan §9 allocator and calculator cases (256 h example, at capacity, zero and
  negative available, 2x split boundary, 4.5 h skip, all-or-nothing, specialists first, shuffled
  input, alias match, proficiency below minimum); property check that no load exceeds available;
  `TaskGraphValidator`; every verifier rule; both tools (bad input -> error result);
  `PlanAllocator` rejects a negative estimate.
- **Agents (workflow)**: events in order (`BlueprintApproved`, `DecomposingTasks`,
  `AllocatingCapacity`, `PlanProposed`); digest text "assign everything to one person" has no
  effect; garbled JSON twice -> `TasksInvalid` + retry offer; retry in a new facade runs only the
  decomposer; restart after the decomposer resumes at the allocator; topology-2 checkpoint ->
  `CheckpointNotResumable`.
- **Domain**: `CompletePlan` transitions; `CreateNext` numbering, `EstimateChange`.
- **Application**: approval stored mid-stream, v1 in one save, publish after save; v1 number
  rejected once then retried and saved, rejected twice fails (§7 Resolved 4);
  `ChangeTaskEstimate` (0, negative, > max, 3 decimals, unknown task, stale, lost race, success
  recomputes with a fake `IPlanAllocator`); presenter: utilisation null at 0 available hours,
  `basedOnVersionNumber` null for v1, deleted member; latest query.
- **Infrastructure** (PostgreSQL): round trip, owner filter, cascade (project and run), unique number;
  `GetAvailabilityAsync`; options validation.
- **Api**: every §3.2 status code, `Location` header.
- **web**: store loads on `PlanReady`; edit replaces the version; non-numeric input blocked
  client-side; 400 shows the server's field message; "Start new run" button; cards below 960 px,
  table from 960 px;
  409/404 reload latest; table (dependency titles, split task, n/a utilisation); old-run message.
- **Demo** (manual): sample PDF -> approve -> plan v1 -> edit an estimate.

## 6. Work breakdown (|| = parallel with)

0. [ux-designer · design-user-flow + create-wireframe] update `docs/ux/planning-run.md`: stages,
   `PlanReady` panel (tasks, assignments, unassigned, utilisation, inline edit, errors), old
   approved run message. Gaps go back into §3. **Gate 1** (passed).
1. [ai-agent-engineer · add-maf-agent] Abstractions contracts §3.1, stages, failure code,
   `StartPlanning.Policy`, port method. **Contract gate.**
2. [ai-agent-engineer · add-agent-tool] `Allocation/` + `IPlanAllocator` registration, with tests. (after 1)
3. [ai-agent-engineer · add-agent-tool] `Tasks/` validator, vocabulary, verifier, two tools, with tests. (after 1; || 2)
4. [ai-agent-engineer · write-agent-prompt] prompt, proposal, step, with tests. (after 3)
5. [ai-agent-engineer · add-workflow-checkpoint] executors, `RunContext`, shared digest, retry
   edge, graph v3, facade, workflow tests. (after 2, 4)
6. [backend-dev · add-domain-model] statuses, stages, `CompletePlan`, `PlanVersion`, with tests. (after 1; || 2-4)
7. [backend-dev · add-persistence] table, migration, repository, availability adapter, options,
   with tests. (after 6)
8. [backend-dev · add-use-case] job changes, queries, `ChangeTaskEstimate`, presenter, with tests. (after 2, 7; || 5)
9. [backend-dev · add-api-endpoint] routes, with tests. (after 8)
10. [frontend-dev · add-signal-store] model, api service, plan store, run store statuses, with tests. (after 0, 1; || 2-9)
11. [frontend-dev · build-ui-component] task breakdown, utilisation, inline edit, with tests. (after 10)
12. [docs-sync · update-codebase-tour] `Allocation/`, `Tasks/`, `Plans/`, plan view; run status diagram.

AC map: AC1 -> 4, 5, 8; AC2/AC3 -> 2; AC4 -> 8, 9, 11; AC5 -> 3, 4, 5; AC6 -> 5, 8.

## 7. Risks and decisions

- Greedy allocation can leave a task unassigned that a swap would fit (accepted; 5b addresses it).
- The digest in shared state must survive the checkpoint-1 pause; step 5 proves it with a resume test.
- Unassigned tasks show only the reason; advice comes on Day 6.
- **Resolved 1** (Gate 1, as recommended): the pool has no leave data, so the adapter passes
  `LeaveHours = 0` (shown as "Leave 0 h"); the formula is fully tested with leave; leave entry
  comes with What-If (Day 7).
- **Resolved 2** (Gate 1, as recommended): runs approved under Day 4 are not continued; the user
  starts a new run.
- **Resolved 3** (Gate 1, as recommended): each estimate edit creates a new plan version.
- **Resolved 4** (code review, user-approved): `RunPlanningJobHandler` numbers v1 with
  `NextNumberAsync` (project max + 1), which can race with a concurrent estimate edit on the
  previous plan that takes the same number. On a unique-index rejection of `(ProjectId, Number)`
  the job reads the next number again and retries the insert **once**; a second rejection fails
  the job as an unexpected error. One retry is enough because only one edit can win each number;
  backend-dev implements it with a test for the rejected-then-succeeds path.
- **Resolved 5** (code review, user-approved): an edit to the same hours still creates a new
  version, consistent with Resolved 3 ("each edit makes a version"). No no-op check.
- **Resolved 6** (code review, UX changes approved; spec in
  [planning-run.md](../ux/planning-run.md), updated by ux-designer): the plan view gets a
  secondary "Start new run" button; tasks show as cards below 960 px and as a table from 960 px;
  client validation as in §3.2.

## 8. ADRs

None (ADR 0023 covers on-demand facades; 0014 the allocation). Departures from the architecture
plan: estimate edits recompute through `IPlanAllocator` in Application, not the replan workflow
(no LLM in 5a); the policy is host configuration, stored per version; `PlanProposal` has no
review or risk parts and no pins yet; `PlanReady` replaces the plan's `Completed`; route
`estimate-changes` is new. Decided in code review: the `RunId` FK uses **cascade delete**, not
set null as first planned, because `RunId` is non-nullable and a run is deleted only together with
its project (which already cascades to its versions), so set null would need a nullable `RunId`
for no benefit; validation 400s carry no `code` (§3.2). `ApproveBlueprint` removal and the new port method change pre-1.0
surfaces. devex-engineer adds `IPlanAllocator` to the facade list in `.claude/rules/architecture.md`.
