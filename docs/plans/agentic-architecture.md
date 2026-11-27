# Plan: Agentic architecture (workflow, C#-assigned matching, MCP tools; knowledge base next release)

- **Status**: Approved at gate 1 (2026-11-27). The knowledge base (RAG) is deferred past v1.
- **Date**: 2026-11-27
- **Decisions**: [ADR 0014](../adr/0014-deterministic-planning-workflow-with-csharp-allocation.md)
  (workflow, C# assigns; Accepted), [ADR 0015](../adr/0015-external-mcp-tools-through-a-host-port.md)
  (MCP; Accepted), [ADR 0016](../adr/0016-knowledge-base-of-reference-projects.md) (knowledge
  base; Proposed, next release).
- **Packages**: [Agent Framework](../dependencies/agent-framework-workflows.md) and
  [MCP client](../dependencies/mcp-client.md) in v1;
  [vector search](../dependencies/vector-search.md) next release.
- **Requirements**: [blueprint](../product/blueprint.md) (updated with the approved changes).

**v1 and next release at a glance**

| Part | v1 | Next release |
|---|---|---|
| Workflow, map fan-out/fan-in, checkpoint 1, replan workflow | yes | |
| C# allocator, Resource Matcher as explainer, suggestions | yes | |
| External MCP tools (Microsoft Learn only, HTTP only) | yes (Day 8) | |
| Knowledge base, precedents, embeddings, sample reference projects | | yes |
| End-of-life checks (deterministic C# port) | | later |

## 1. Goal

A user uploads requirements, starts a plan and watches it progress live. The run reads every
chunk, builds a tech blueprint, waits for approval, then produces tasks, an allocation in which
**every hour is placed by C#**, an explanation of that allocation, and a gap and risk review.
Optionally, the Solution Architect and the Gap & Risk Reviewer consult the Microsoft Learn MCP
server and cite pages from it. The run survives a restart, never blocks a thread on a human, and
nothing an LLM or an external server says can change a number, a tag or an assignment.

In the next release, the Solution Architect and Task Decomposer also see **precedents** from the
user's own earlier reference projects, with citations (§7).

Acceptance criteria covered in v1: FR-3, FR-8 to FR-15 (pipeline), FR-18 (external tools),
FR-21 (explanations and suggestions), NFR-3 (resumable run), NFR-4, NFR-5, NFR-6, NFR-8, NFR-9,
NFR-10. Next release: the reference project and precedent requirements in the blueprint's
"Next release" section.

## 2. Design

### 2.1 Orchestration pattern and why

**Code-driven orchestration**: a fixed MAF workflow graph (`WorkflowBuilder`, executors,
edges). The order of steps is known, so an LLM supervisor would only add cost and a way to skip
steps. Patterns named in the code:

- **Pipeline** of executors, each agent executor followed by a C# **verifier** executor.
- **Map-reduce** with MAF **fan-out / fan-in** for the Requirements Analyst (ADR 0011).
- **Request/response** (`RequestPort`) for checkpoint 1.
- **Null Object** for the optional port: `NoExternalToolSource` (v1); `NoPrecedentSource`
  comes with the knowledge base.
- **Decorator** (`ExternalToolGuard : DelegatingAIFunction`) around every external tool.
- **Facade** (`IPlanningWorkflow`, `IReplanningService`) so Application never sees MAF types.

### 2.2 Per project (one line per type)

Items marked *(next release)* are not built in v1.

**ReqMapper.Agents.Abstractions** (contracts only, see §3)
- `AgentNames`, `AgentDescriptor(Name, RequiresToolCalling, AcceptsExternalTools)`, `AgentCatalog.All`.
- Facades: `IPlanningWorkflow`, `IReplanningService`, `ISkillAliasSuggester`, `IWhatIfParser`.
- Ports: `IResourcePoolSource`, `ISkillAliasSource`, `ISkillNameNormaliser` (unchanged),
  `IRequirementsDocumentSource` (paged, replaces ADR 0011's stream shape),
  `IPlanningCheckpointStore` (renamed from `ICheckpointStore`, because MAF has its own
  `ICheckpointStore<TStoreObject>`; shape fixed here), **new** `IExternalToolSource`.
  *(next release)* `IPrecedentSource`.
- Contract records for every message between executors (§3.2) and `PlanningUpdate` events.
- New package reference: `Microsoft.Extensions.AI.Abstractions` (for `AIFunction` in
  `ExternalTool`); allowed by the agent-framework rules.

**ReqMapper.Agents**
- `Workflow/PlanningWorkflowFactory`: builds a fresh workflow per run (MAF state isolation); K
  map workers from the run's recorded parallelism.
- `Workflow/ReplanWorkflowFactory`: allocator → matcher → risk → reviewer, same executor classes.
- `Workflow/PlanningWorkflowFacade` (`IPlanningWorkflow`): runs/resumes with a
  `CheckpointManager` backed by `PortCheckpointStore`; maps MAF events to `PlanningUpdate`.
- `Workflow/PortCheckpointStore`: MAF's JSON checkpoint store contract, backed by our
  `IPlanningCheckpointStore` port.
- `Workflow/PlanningProgressEvent`: custom `WorkflowEvent` (stage, agent, done, total).
- `Workflow/Executors/*`: one class per executor in §4.1.
- `Agents/<AgentName>/`: agent factory (stable `ChatClientAgentOptions.Id` = `AgentNames` constant),
  input/output records, prompt file under `Prompts/<AgentName>.md`.
- `Agents/AgentStepRunner`: runs one agent call: keyed client, structured output, schema
  validation, one repair attempt, progress and activity.
- `Analysis/QuoteVerifier`, `Analysis/EvidenceReducer`: verified quotes, merge and de-dup.
- `Blueprint/OriginTagPolicy`: sets Pool-Aligned/Recommended and Potential Gap from pool counts.
- `Matching/SkillMatcher` (ADR 0013), `Matching/AvailableHoursCalculator` (FR-12 formula).
- `Allocation/CapacityAllocator`: the deterministic assignment rule (§4.3).
- `Allocation/AllocationSuggestionChecker`: re-runs the allocator with a suggested pin.
- `Tasks/TaskGraphValidator`: unknown dependencies and cycles.
- `Risk/PlanRiskAnalyzer`: FR-13 findings (unassignable, overload, bus factor, bottleneck).
- `Tools/*`: the in-process `AIFunction`s in §5 (thin wrappers over the classes above).
- `ExternalTools/ExternalToolGuard`, `ExternalTools/ExternalToolCallLedger`.
- `ReqMapperAgentsOptions`: `MapParallelism`, `MapBatchSizePerWorker`, `MaxRepairAttempts`,
  `ExternalTools` (call timeout, max calls per step, max argument and result characters).
- *(next release)* `Knowledge/PrecedentQueryBuilder`, `Knowledge/PrecedentHoursSummary`,
  `PrecedentRetriever` executors, and `Precedents` options (max results, minimum similarity).

**ReqMapper.Domain**
- `PlanningRun` (owner, project, status `Running | AwaitingBlueprintReview | Completed |
  Failed | Cancelled`, map parallelism, latest checkpoint ID, failure reason).
- `WorkflowCheckpoint` (owner, run, checkpoint ID, parent ID, payload, created at).
- `PlanVersion` gains accepted suggestions and rejected suggestions (display only).
- *(next release)* `ReferenceProject`, `KnowledgeItem`.

**ReqMapper.Application**
- `Planning/StartPlanningRun`, `Planning/DecideBlueprint`, `Planning/ResumeInterruptedRuns`,
  `Planning/ApplyAllocationSuggestion` (a pin change set → new version, reuses FR-14/15).
- Ports: `IPlanningRunRepository`, `IPlanningJobQueue`.
- *(next release)* `KnowledgeBase/MarkPlanVersionAsReference`, `UnmarkReferenceProject`,
  `IndexReferenceProject`; port `IKnowledgeIndex`.

**ReqMapper.Infrastructure**
- `Agents/EfPlanningCheckpointStore` (`IPlanningCheckpointStore`), paged
  `Agents/EfRequirementsDocumentSource`. Adapters for the library's ports live in
  `Infrastructure/Agents/` (ADR 0002).
- `PlanningJobWorker` (`BackgroundService`, `Channel` queue, owner scope via `JobCurrentUser`,
  same pattern as ingestion); publishes `PlanningUpdate`s to the SSE progress publisher.
- `Agents/ExternalTools/McpServerCatalog` (hosted service: connect, list, filter by allow-list,
  cache), `Agents/ExternalTools/McpExternalToolSource` (`IExternalToolSource`),
  `Agents/ExternalTools/ExternalToolsOptions` + validator. The only place that references
  `ModelContextProtocol.Core`.
- *(next release)* `EfPrecedentSource`, `EfKnowledgeIndex`, `Ai/EmbeddingGeneratorRegistration`
  from `Llm:Embeddings` (a LiteLLM endpoint with `Embeddings: true`).

**ReqMapper.Api**
- `Endpoints/Planning/`: start run, run status, SSE events, blueprint decision, apply suggestion.
- `Endpoints/Integrations/`: external tool server status (read-only).
- *(next release)* `Endpoints/KnowledgeBase/`: mark/unmark reference, list references.

**src/web** (after the UX spec)
- Live run progress (stages, chunk counter, warnings such as "external tools unavailable").
- Blueprint and risk views: external reference chips (source + link).
- Allocation board: explanations, *Suggestions* with Apply, *Rejected suggestions* (collapsed);
  after a What-If change, numbers first, then explanations and review stream in.
- Settings: external tool server status.
- *(next release)* precedent chips ("Similar to: Alpha, task *Payments API*, 32 h"), hours range
  of cited precedents, "Use as reference project" in the plan version menu.

## 3. Contracts

### 3.1 Ports and facades (Abstractions)

**v1**

```csharp
public sealed record AgentDescriptor(string Name, bool RequiresToolCalling, bool AcceptsExternalTools);

public interface IPlanningWorkflow
{
    IAsyncEnumerable<PlanningUpdate> StartAsync(StartPlanning request, CancellationToken cancellationToken);
    IAsyncEnumerable<PlanningUpdate> ResumeWithBlueprintDecisionAsync(PlanningRunId runId, BlueprintDecision decision, CancellationToken cancellationToken);
    IAsyncEnumerable<PlanningUpdate> ResumeAfterInterruptionAsync(PlanningRunId runId, CancellationToken cancellationToken);
}

public interface IReplanningService
{
    IAsyncEnumerable<PlanningUpdate> ReplanAsync(ReplanRequest request, CancellationToken cancellationToken);
}

public interface IRequirementsDocumentSource   // changed: paged, so a checkpoint can hold a position
{
    ValueTask<int> CountChunksAsync(ProjectRef project, CancellationToken cancellationToken);
    IAsyncEnumerable<RequirementsChunk> ReadChunksAsync(ProjectRef project, ChunkPosition after, int maxCount, CancellationToken cancellationToken);
}

public interface IPlanningCheckpointStore   // renamed from ICheckpointStore: MAF has ICheckpointStore<TStoreObject>
{
    ValueTask SaveAsync(PlanningRunId runId, WorkflowCheckpointRecord checkpoint, CancellationToken cancellationToken);
    ValueTask<WorkflowCheckpointRecord?> FindAsync(PlanningRunId runId, string checkpointId, CancellationToken cancellationToken);
    ValueTask<WorkflowCheckpointRecord?> FindLatestAsync(PlanningRunId runId, CancellationToken cancellationToken);
}
public sealed record WorkflowCheckpointRecord(string CheckpointId, string? ParentCheckpointId, JsonElement Payload, DateTimeOffset CreatedAt);

public interface IExternalToolSource
{
    ValueTask<IReadOnlyList<ExternalTool>> GetToolsAsync(string agentName, CancellationToken cancellationToken);
}
public sealed record ExternalTool(string SourceName, AIFunction Function, IReadOnlyList<string> AllowedUrlHosts);
```

`AllowedUrlHosts` is the server's configured host allow-list (§3.4); `ExternalToolGuard`
rejects any URL argument whose host is not on it (§6).

**Next release** (not added in v1; no placeholder types or fields)

```csharp
public interface IPrecedentSource
{
    ValueTask<IReadOnlyList<Precedent>> FindAsync(PrecedentQuery query, CancellationToken cancellationToken);
}
public sealed record PrecedentQuery(PrecedentKind Kind, string Text, int MaxResults);
public enum PrecedentKind { ProjectSummary, BlueprintChoice, Task }
public sealed record Precedent(string PrecedentId, PrecedentKind Kind, string SourceProjectName,
    string SourcePlanVersionLabel, string Text, PrecedentFacts Facts, double Similarity);
public sealed record PrecedentFacts(string? Layer, string? Technology, string? SkillKey, int? MinimumProficiency, decimal? EstimatedHours);
```

All ports are resolved from the run's DI scope (one user per scope, ADR 0012). `FindAsync`
returning `null` means "no checkpoint", which is a normal state, not a failure.

### 3.2 Message records between executors (Abstractions, immutable)

| Record | Fields (abridged) |
|---|---|
| `StartPlanning` | `PlanningRunId RunId`, `ProjectRef Project`, `int ProjectWeeks` |
| `ChunkBatchRequest` | `ChunkPosition After`, `bool RetryPass` |
| `ChunkSlice` | `int Slot`, `IReadOnlyList<RequirementsChunk> Chunks` (may be empty) |
| `ChunkEvidence` | `int Slot`, `IReadOnlyList<Evidence> Evidence`, `IReadOnlyList<ChunkFailure> Failures` |
| `Evidence` | `EvidenceId Id`, `EvidenceKind Kind` (Capability, MandatedTech, PreferredTech), `string Statement`, `string Quote`, `SourceLocation Location` |
| `RequirementsDigest` | `IReadOnlyList<Capability>`, `IReadOnlyList<TechEvidence>` (each with `EvidenceId`s) |
| `BlueprintProposal` (LLM) | per choice: `Layer`, `Technology`, `ClaimedOrigin`, `Rationale`, `EvidenceIds`, `ExternalReferences` |
| `TechBlueprint` (verified) | per choice: `Layer`, `Technology`, `SkillKey`, `OriginTag`, `bool PotentialGap`, `int PoolHolderCount`, `Rationale`, verified `Evidence`, `ExternalReferences` |
| `BlueprintReviewRequest` / `BlueprintDecision` | blueprint / `IReadOnlyList<ChoiceSwap>` (with `MandatedSwapConfirmed`), `bool Approved` |
| `TaskBreakdown` | `PlanTask(TaskId, Title, Layer, SkillKey, MinimumProficiency, EstimatedHours, DependsOn)` |
| `AllocationInput` | tasks, `MemberAvailability(MemberId, SkillLevels, WeeklyCapacity, LeaveHours)`, alias groups, pins, `PlanningPolicy` |
| `AllocationResult` | `Assignment(TaskId, MemberId, Hours)`, `UnassignedTask(TaskId, UnassignedReason)`, `MemberLoad(MemberId, AvailableHours, AssignedHours)` |
| `AllocationCommentary` (LLM) | `Explanation(TaskId, MemberId?, Text)`, `SuggestedPin(TaskId, MemberId, Hours, Reason)` |
| `AllocationReview` (verified) | explanations, `AcceptedSuggestion`s, `RejectedSuggestion(SuggestedPin, RejectionReason)` |
| `RiskFindings` (C#) | `RiskFinding(FindingId, Kind, TaskIds, MemberIds, SkillKey, Metrics)` |
| `RiskReview` (verified) | per finding: `Recommendation`; advisory items `AdvisoryRisk(Text, ExternalReferences)` |
| `PlanProposal` | blueprint, tasks, allocation, allocation review, risk findings, risk review, pool snapshot |

Next release adds `PrecedentIds` to `BlueprintProposal`, `PrecedentCitations` to
`TechBlueprint` and `PlanTask`, and `PrecedentHoursRange?` to `PlanTask`. These are additive.
A run paused at checkpoint 1 across the upgrade may not resume; it then fails with "start a new
run" (§4.5).

`UnassignedReason`: `NoQualifiedMember`, `InsufficientCapacity`, `PinnedMemberNotQualified`,
`PinnedMemberOverCapacity`. `RejectionReason`: `UnknownTask`, `UnknownMember`,
`MemberNotQualified`, `ExceedsAvailableHours`, `PortionBelowMinimumSplit`,
`HoursDoNotMatchEstimate`, `WouldUnassignOtherTask`, `ConflictsWithUserPin`.

`PlanningUpdate` (abstract record): `StageProgressed(Stage, AgentName?, Done, Total)`,
`StepWarning(Stage, WarningCode, Message)`, `BlueprintAwaitingReview(TechBlueprint)`,
`AllocationRecomputed(AllocationResult, RiskFindings)` (replan: C# numbers before the LLM steps),
`PlanProposed(PlanProposal)`, `RunFailed(Stage, FailureCode, Message)`.

Agents with external tools get **no member display names**: `MemberAvailability` and
`RiskFinding` carry `MemberId` only; names are resolved by the UI. The What-If Parser still gets
names (it must resolve "Rahul") and has no external tools.

### 3.3 Endpoints

**v1**

| Method and route | Result |
|---|---|
| `POST /api/projects/{projectId}/planning-runs` | `202` `{ runId }`; `404` project; `409` a run is already active; `422` no ready documents |
| `GET /api/projects/{projectId}/planning-runs/{runId}` | `200` `{ runId, status, stage, failure? }`; `404` |
| `GET /api/projects/{projectId}/planning-runs/{runId}/events` | SSE of `PlanningUpdate` DTOs |
| `POST /api/projects/{projectId}/planning-runs/{runId}/blueprint-decision` | `202`; `409` not awaiting review; `422` Mandated swap without confirmation, unknown choice |
| `POST /api/projects/{projectId}/plan-versions/{versionId}/suggestions/{suggestionId}/apply` | `201` new version; `409` suggestion stale (version changed) |
| `GET /api/integrations/external-tools` | `200` list `{ server, connected, tools[], agents[] }` (no keys, no URLs with secrets) |

**Next release**

| Method and route | Result |
|---|---|
| `PUT /api/projects/{projectId}/plan-versions/{versionId}/reference` | `202` (indexing queued); `409` knowledge base not configured |
| `DELETE /api/projects/{projectId}/plan-versions/{versionId}/reference` | `204` |
| `GET /api/knowledge-base/references` | `200` list `{ projectName, versionLabel, markedAt, indexStatus }` |

All failures are RFC 7807 ProblemDetails. Angular models mirror these DTOs; the UX spec may add
fields (fed back into this section).

### 3.4 Configuration (host, v1)

```json
"ExternalTools": {
  "Servers": {
    "MicrosoftLearn": {
      "Url": "https://learn.microsoft.com/api/mcp",
      "ConnectTimeout": "00:00:10",
      "AllowedUrlHosts": [ "learn.microsoft.com" ],
      "Agents": {
        "SolutionArchitect": [ "microsoft_docs_search", "microsoft_docs_fetch" ],
        "GapRiskReviewer": [ "microsoft_docs_search" ]
      }
    }
  }
},
"ReqMapperAgents": {
  "MapParallelism": 4, "MapBatchSizePerWorker": 2, "MaxRepairAttempts": 1,
  "ExternalTools": { "CallTimeout": "00:00:20", "MaxCallsPerStep": 5, "MaxArgumentCharacters": 500, "MaxResultCharacters": 8000 }
}
```

`ReqMapperAgents` is the library's own section (bound to `ReqMapperAgentsOptions`). It is named
after the library so it is not confused with `Llm:Agents` (model per agent, ADR 0010) or
`ExternalTools:Servers:<Name>:Agents` (tool allow-list per agent).

Microsoft Learn needs no key. The `ApiKeyHeader` option exists for later servers; such keys
come from user secrets or environment variables only and are never logged. An empty
`ExternalTools:Servers` turns the feature off. A server entry without `Url`, or with a
non-HTTP(S) URL, fails validation (no stdio in v1). `AllowedUrlHosts` holds bare host names (no
scheme or path); when it is empty, every URL argument to that server's tools is rejected.

Next release adds `Llm:Endpoints:<LiteLLM entry>.Embeddings: true`, `Llm:Embeddings`
(`Endpoint`, `Model`) and `ReqMapperAgents:Precedents` (`MaxResults` 5, `MinimumSimilarity`
0.75).

## 4. Flow

### 4.1 Executor graph (v1)

```mermaid
flowchart TD
    S["PlanningStart (C#)<br/>in StartPlanning, out ChunkBatchRequest<br/>emits: stage Analysing, total chunks"] --> B
    B["ChunkBatcher (C#)<br/>reads next K x B chunks via IRequirementsDocumentSource<br/>out ChunkSlice per slot (empty allowed)"]
    B -- "fan-out (target by slot)" --> W1["AnalystWorker 1<br/>Requirements Analyst, NO tools<br/>schema check, QuoteVerifier on its chunk"]
    B -- "fan-out" --> W2["AnalystWorker 2"]
    B -- "fan-out" --> WK["AnalystWorker K"]
    W1 -- "fan-in barrier: ChunkEvidence" --> C
    W2 --> C
    WK --> C
    C["EvidenceCollector (C#)<br/>appends verified evidence (checkpointed state)<br/>emits: chunks done / total"]
    C -- "switch: more chunks or retry pass" --> B
    C -- "switch: done, failures remain" --> F["RunFailure (C#)<br/>yields RunFailed: N chunks not analysed"]
    C -- "switch: done" --> R["EvidenceReducer (C#)<br/>merge, de-dup, EvidenceIds<br/>out RequirementsDigest"]
    R --> SA["SolutionArchitect agent<br/>tools: list_pool_skills, count_skill_holders,<br/>+ Microsoft Learn MCP (via IExternalToolSource)"]
    SA --> BV["BlueprintVerifier (C#)<br/>EvidenceIds exist, OriginTagPolicy, pool counts,<br/>Potential Gap, external citations"]
    BV --> P1{{"RequestPort BlueprintReview<br/>CHECKPOINT 1: run paused, checkpoint stored"}}
    P1 -- "BlueprintDecision (resume)" --> BD["BlueprintDecisionApplier (C#)<br/>swaps, Mandated confirmation, re-tag"]
    BD --> TD["TaskDecomposer agent<br/>tools: list_skill_vocabulary, validate_task_graph"]
    TD --> TV["TaskBreakdownVerifier (C#)<br/>skills to keys, proficiency 1-5, hours > 0,<br/>deps, cycles"]
    TV -- "cycle, attempt 1" --> TD
    TV -- "cycle after repair" --> F
    TV --> AL["CapacityAllocator (C#)<br/>FR-12 available hours, pins, assign, split"]
    AL --> RM["ResourceMatcher agent (explainer)<br/>tool: check_allocation_adjustment"]
    RM --> AV["AllocationCommentaryVerifier (C#)<br/>drop bad explanations, re-run each suggested pin"]
    AV --> RA["PlanRiskAnalyzer (C#)<br/>FR-13 findings"]
    RA --> GR["GapRiskReviewer agent<br/>recommendations,<br/>+ Microsoft Learn MCP (via IExternalToolSource)"]
    GR --> GV["RiskReviewVerifier (C#)<br/>finding IDs exist, advisory items labelled"]
    GV --> PA["PlanAssembler (C#)<br/>yields PlanProposal; the app saves it as plan v1"]
```

- **Checkpoint 2 is app state**, not a workflow pause: the workflow ends at `PlanAssembler`, the
  app saves plan version 1, and the allocation board, What-If chat and versions work on app data.
- Every executor emits a `PlanningProgressEvent` on entry and exit, and an OpenTelemetry
  activity with agent name and stage (NFR-9). MAF's own events (`ExecutorFailedEvent`,
  `WorkflowErrorEvent`, `RequestInfoEvent`, `SuperStepCompletedEvent`) are mapped by the facade.
- C# invariant re-checks run in every box marked (C#) after an agent, and again in the replan
  workflow (`AL → RM → AV → RA → GR → GV → PA`), which What-If changes, applied suggestions and
  estimate edits use. The replan workflow yields `AllocationRecomputed` right after `RA`, so the
  UI shows the new numbers first; explanations and the review then stream in (gate 1 decision).
- The fan-in barrier waits for all K workers, so the batcher always sends K slices; an empty
  slice returns empty evidence at once.
- On-demand agents outside the workflow: Skill Alias Suggester (`ISkillAliasSuggester`) and
  What-If Parser (`IWhatIfParser`); their outputs are validated in C# before anything is stored.

**Later extension (next release, ADR 0016)**: two C# `PrecedentRetriever` executors are
inserted, one between `R` and `SA` and one between `BD` and `TD`. They call `IPrecedentSource`
and pass precedents as a delimited block; `BV` and `TV` then also check precedent citations and
`TV` computes the hours range. Inserting them changes the topology, so runs paused at checkpoint
1 across that upgrade cannot resume (§4.5).

### 4.2 Main scenario

1. `POST planning-runs` → `StartPlanningRun` checks ready documents, creates `PlanningRun`
   (status Running, `MapParallelism` from options), enqueues a job, returns `202`.
2. `PlanningJobWorker` opens an owner scope and calls `IPlanningWorkflow.StartAsync`; each
   `PlanningUpdate` goes to the SSE publisher; MAF checkpoints after each superstep are saved
   through `IPlanningCheckpointStore` (latest one kept, plus the checkpoint-1 one).
3. Map loop until all chunks are done → reducer → architect (may call Microsoft Learn) →
   verifier → `RequestInfoEvent` from the port. The facade yields `BlueprintAwaitingReview`; the
   worker saves the blueprint, sets status AwaitingBlueprintReview and ends the run object.
4. User approves (`POST blueprint-decision`) → `DecideBlueprint` validates (Mandated swap needs
   confirmation, FR-10), enqueues a resume job → `ResumeWithBlueprintDecisionAsync` rebuilds the
   same graph, `ResumeStreamingAsync` from the checkpoint, answers the re-emitted
   `RequestInfoEvent` with `SendResponseAsync(request.CreateResponse(decision))`.
5. Decomposer → allocator → explainer → risk → reviewer → `PlanProposed`; the worker saves plan
   version 1 and marks the run Completed; its checkpoints are deleted.

### 4.3 The allocation rule (deterministic, ADR 0014)

1. `AvailableHoursCalculator`: (weekly capacity × project weeks − leave hours) × ceiling.
2. Pins first. A pinned member who does not qualify or lacks hours makes the task unassigned
   with `PinnedMemberNotQualified` / `PinnedMemberOverCapacity` (never silently ignored).
3. Remaining tasks ordered by: fewest qualified members, then most hours, then `TaskId` (ordinal).
4. Candidates for a task: qualified members (`SkillMatcher`, FR-3) ordered by fewest
   qualifications across the plan's required skills (specialists first, so multi-skilled people
   stay free), then most remaining hours, then `MemberId` (ordinal).
5. Whole task to the first candidate whose free hours cover it. Otherwise, if the task has at
   least twice the minimum split portion (`min`), split it. A task under `2 × min` is never
   split. The split walks the candidates in order with `remaining` = the task's hours. For a
   candidate with `free` hours:
   1. `take = min(free, remaining)`. If `take < min`, skip the candidate.
   2. If `0 < remaining − take < min`, the rest would be a portion below the minimum, so set
      `take = remaining − min` (leaving exactly `min` for later candidates). If now
      `take < min`, skip the candidate.
   3. Record the portion `(candidate, take)` and subtract `take` from `remaining`. Stop when
      `remaining` is 0.

   So every portion is ≥ `min`, and the rest after every portion is 0 or ≥ `min`. Example: `min` 4 h,
   `remaining` 5 h, a candidate with 4.5 h free: `take` 4.5 leaves 0.5, `take` 5 − 4 = 1 is
   below 4, so the candidate is skipped. Hours are `decimal`, never rounded.
6. All-or-nothing: if the candidates cannot cover the whole task, no hours are consumed and the
   task is unassigned (`NoQualifiedMember` or `InsufficientCapacity`).

### 4.4 Matcher boundary, including a rejected suggestion

1. `CapacityAllocator` returns the allocation; nothing after it may change it.
2. The Resource Matcher gets the allocation as delimited data, writes explanations, and may call
   `check_allocation_adjustment(taskId, memberId, hours)` before suggesting a pin.
3. `AllocationCommentaryVerifier`: explanation whose (task, member) pair is not in the result →
   dropped. Each `SuggestedPin` → allocator re-run with that pin added; if any invariant fails or
   another task becomes unassigned → `RejectedSuggestion(pin, reason)`; otherwise
   `AcceptedSuggestion` with the resulting diff (hours per person).
4. Rejected suggestions are stored and shown collapsed with their reason; no LLM retry. An
   accepted suggestion takes effect only when the user applies it (`apply` endpoint), as a pin
   change set → new plan version.

### 4.5 Failure and retry

| Failure | Behaviour |
|---|---|
| Transient LLM error | ADR 0010 retry and fallback chain, inside the call |
| Chain exhausted for one chunk | Recorded as `ChunkFailure`; one retry pass after the main pass; still failing → `RunFailed` "N of M chunks could not be analysed", run resumable from its last checkpoint |
| Schema-invalid agent output | One repair attempt with the validation errors, then `RunFailed` with the stage |
| Task cycle | One repair round trip to the Task Decomposer, then `RunFailed` |
| Microsoft Learn MCP down, slow, rate-limited or error | Guard returns a tool error result; agent continues; `StepWarning` "external tools unavailable" |
| Process restart while Running | `ResumeInterruptedRuns` (startup) resumes from the latest checkpoint; if the checkpoint cannot be restored (topology changed) the run is marked Failed with "start a new run" |
| User cancels | Token cancels; run Cancelled; checkpoints kept until the run is deleted |
| *(next release)* Embedding endpoint down | No precedents; `StepWarning`; run continues |

### 4.6 Workflow state and checkpoint shape

- MAF checkpoint = executor states + pending messages + pending requests + shared state, at the
  end of each superstep ([checkpoints](https://learn.microsoft.com/agent-framework/workflows/checkpoints)).
- Executor state we add (`OnCheckpointingAsync` / `OnCheckpointRestoredAsync`):
  `ChunkBatcher` (next position, retry list), `EvidenceCollector` (verified evidence, failures,
  done count), `TaskDecomposer` repair counter. Everything else travels as messages.
- Serialised as JSON with a source-generated `JsonSerializerContext` for our records.
- Host row: `WorkflowCheckpoint(OwnerId, RunId, CheckpointId, ParentCheckpointId, Payload JSON,
  CreatedAt)`, owner-filtered. Checkpoint payloads are trusted data written only by the
  workflow; no endpoint accepts or returns them.

## 5. Agent and tool catalogues

### 5.1 Agents (v1)

| Agent | Job | Input → output | Tools | RequiresToolCalling | Accepts external (MCP) | Untrusted input it sees |
|---|---|---|---|---|---|---|
| Requirements Analyst | Evidence from one chunk | `RequirementsChunk` → `ChunkAnalysis` | none | no | **never** (NFR-4) | chunk text |
| Solution Architect | Choose tech per layer | digest + pool skill counts → `BlueprintProposal` | `list_pool_skills`, `count_skill_holders` | yes | yes (Microsoft Learn) | digest quotes, MCP results |
| Task Decomposer | Tasks with skill, proficiency, estimate, deps | approved blueprint + digest → `TaskBreakdownProposal` | `list_skill_vocabulary`, `validate_task_graph` | yes | no | digest quotes |
| Resource Matcher | Explain the C# allocation, suggest pins | `AllocationResult` + tasks + member IDs/skills → `AllocationCommentary` | `check_allocation_adjustment` | yes | no | none from documents (task titles only) |
| Gap & Risk Reviewer | Recommend hire/upskill, narrate risks | `RiskFindings` + blueprint → `RiskReviewProposal` | none in-process | no (yes when MCP is configured, checked at startup) | yes (Microsoft Learn) | task titles, MCP results |
| Skill Alias Suggester | Propose alias groups | unconfirmed skill names → `AliasSuggestions` | none | no | no | skill names typed by users |
| What-If Parser | Sentence → structured changes | message + roster (IDs, names) → `ChangeSetProposal` | none | no | no | chat message |
| Presentation (optional) | Deck content | `PlanProposal` → deck outline | MAF Agent Skill (separate package) | per skill | no | plan text |

Next release: the Solution Architect and Task Decomposer also receive precedents (untrusted).

### 5.2 Tools (v1)

| Tool | Agent(s) | Arguments | Result | Invariants checked | On failure |
|---|---|---|---|---|---|
| `list_pool_skills` | Solution Architect | none | `[{skillKey, skillDisplayName, holderCount}]` | counts via `SkillMatcher` and confirmed aliases only | n/a (pure) |
| `count_skill_holders` | Solution Architect | `skillName`, `minimumProficiency?` (1–5) | `{skillKey, holderCount, matchedThroughAlias}` | name normalised by `ISkillNameNormaliser`; proficiency range | invalid argument → error result naming the rule |
| `list_skill_vocabulary` | Task Decomposer | none | blueprint skill keys + pool skill keys | keys only, no names | n/a |
| `validate_task_graph` | Task Decomposer | `[{taskKey, dependsOn[]}]` | `{valid, unknownDependencies[], cycles[[...]]}` | unique keys, known deps, acyclic | malformed input → error result |
| `check_allocation_adjustment` | Resource Matcher | `taskId`, `memberId`, `hours` | `{accepted, reason?, memberRemainingHours, otherTasksUnassigned[]}` | same checks as `AllocationSuggestionChecker` | unknown IDs → `accepted: false` with reason |
| `MicrosoftLearn_microsoft_docs_search`, `MicrosoftLearn_microsoft_docs_fetch` (MCP) | Solution Architect (both), Gap & Risk Reviewer (search) | per server schema; length-capped | delimited external data, length-capped | name clash, timeout, call budget, URL arguments on the server's `AllowedUrlHosts` | error result, `StepWarning`; cancellation propagates |

Retrieval of precedents (next release) is **not** a tool: C# executors query `IPrecedentSource`
before the agent runs. Every tool catches only expected exceptions at the tool boundary, logs
them, and returns an error result; the verifier after the agent re-checks everything anyway.

## 6. MCP design (ADR 0015, v1)

- **Boundary**: the host owns MCP (`ModelContextProtocol.Core` in Infrastructure); the library
  receives `AIFunction`s through `IExternalToolSource` and decides which agents may have them
  (`AgentDescriptor.AcceptsExternalTools`: Solution Architect, Gap & Risk Reviewer only).
- **Server**: Microsoft Learn MCP only (`https://learn.microsoft.com/api/mcp`; free, no key,
  read-only; [docs](https://learn.microsoft.com/training/support/mcp)). Off until configured.
- **Configuration**: `ExternalTools:Servers:<Name>` with URL (Streamable HTTP only), optional
  key header from secrets, an allow-list of URL hosts, and an allow-list of tools per agent.
  Validation fails at startup on unknown agents, agents that do not accept external tools, a
  non-HTTP(S) URL, or an agent granted external tools without a tool-calling endpoint in its
  `Llm` chain.
- **Untrusted results**: `ExternalToolGuard` names, caps, times out, budgets and records every
  call, restricts URL arguments to the server's allowed hosts, and delimits the result (full
  list in [ADR 0015](../adr/0015-external-mcp-tools-through-a-host-port.md)). A URL argument
  (any string argument that parses as an absolute URI) must use `https` and a host on
  `AllowedUrlHosts` (exact, case-insensitive match); otherwise the guard returns an error result
  without calling the server. For Microsoft Learn this keeps `microsoft_docs_fetch` on
  `learn.microsoft.com`. Verifiers keep an `ExternalReference` only if its tool was called in
  the same agent step and the URL appeared in that call's result. External results never feed
  tags, counts, hours or assignments.
- **Failures**: tool error result + `StepWarning`; the plan always completes without them.
- **Data that leaves**: the arguments the LLM writes (search phrases that may contain words
  from the digest, blueprint or task titles). Member IDs may appear; member names never do
  (agents with external tools do not receive them). Logged as server, tool and argument length;
  full arguments at Debug only.

**Servers considered (decided at gate 1)**

| Server | Decision | Why |
|---|---|---|
| Microsoft Learn MCP | **v1** | Official, read-only, HTTP, free, no key; grounds .NET, Azure and SQL Server choices with links. Biased to Microsoft technologies. |
| Context7 | not used | A third-party hosted backend sees queries; limits and terms to review; not needed for the v1 demo. |
| endoflife.date (community, stdio via `npx`) | not as MCP | stdio is out of scope, and an end-of-life date that drives a risk must be deterministic. After v1 as a C# port calling the endoflife.date API. |

Fit per agent: MCP helps the Solution Architect (rationale with sources) and, for advisory
risks, the Gap & Risk Reviewer. It does not fit the Requirements Analyst (must stay tool-less),
the Resource Matcher (nothing external improves a C# allocation), the What-If Parser (parsing
only), the Skill Alias Suggester (would send pool skills out for little gain) or the Task
Decomposer (estimates should come from precedents, not web pages).

## 7. Knowledge base / RAG design (next release, ADR 0016)

Not built in v1. Recorded here so v1 does not block it.

- **Scope**: precedents for the Solution Architect and Task Decomposer only; the Analyst still
  reads every chunk (ADR 0011 stands, narrowed, not superseded). Precedents never yield
  Mandated or Preferred tags.
- **Indexed, and when**: only on "Use as reference project" for a plan version: project
  summary, blueprint choices, tasks with estimates. No names, assignments or raw chunks.
  Background job; unmarking deletes the items.
- **Embeddings and store**: `IEmbeddingGenerator` from a LiteLLM proxy entry in
  `Llm:Endpoints` with `Embeddings: true` (key required, no fallback); vectors as BLOBs in SQLite
  with model ID and dimensions; exact cosine ranking in C# (`TensorPrimitives`). sqlite-vec
  avoided for now.
- **Ownership**: `KnowledgeItem` and `KnowledgeItemEmbedding` carry `OwnerId` with the global
  filter; the adapter runs in the owner scope.
- **Use in prompts**: C# builds the queries; results arrive as a delimited untrusted block with
  `PrecedentId`s; verifiers keep only retrieved IDs; C# shows the min/median/max hours of cited
  task precedents.
- **Cold start**: no items or no embedding config → empty precedents, "no precedents" in the
  prompt, UI hint. Two labelled sample reference projects ship with this feature.
- **Before work starts**: confirm that LiteLLM routes embeddings over the OpenAI-compatible
  `/v1/embeddings` path with the OpenAI .NET SDK.
- **Work** (owners as in §10): `ReferenceProject`, `KnowledgeItem` [backend-dev ·
  add-domain-model]; `EfKnowledgeIndex`, `EfPrecedentSource`, embedding registration, indexing
  job [backend-dev · add-persistence]; `IPrecedentSource`, query builder, retriever executors,
  citation checks [ai-agent-engineer · add-agent-tool]; knowledge-base endpoints [backend-dev ·
  add-api-endpoint]; precedent chips and reference toggle [frontend-dev · build-ui-component];
  sample reference projects [backend-dev · add-persistence]; tests in §9 [test-engineer].

## 8. Blueprint impact (applied)

The approved changes are now in the [blueprint](../product/blueprint.md): FR-12 (deterministic
allocator, all or nothing, specialists first), NFR-4 (MCP results untrusted), NFR-6 (what goes
to Microsoft Learn), new FR-18 (external tools), FR-21 (explanations and suggestions), NFR-10
(bounded external calls), new planning-policy rows, out-of-scope additions, follow-ups, the
Day 8 MCP slot, and a "Next release" section for reference projects and precedents. FR-19 and
FR-20 are not v1 requirement numbers; they stay free for the next release.

## 9. Tests

**v1**
- **Agents.Tests (pure)**: `CapacityAllocator` (FR-12 example 256 h; exactly at capacity;
  zero available; split boundaries at 2× minimum; remainder adjustment; the boundary case
  minimum 4 h, 5 h remaining, candidate with 4.5 h free is skipped, never a portion below 4 h;
  all-or-nothing; pins unqualified and over capacity; specialists first; same result for
  shuffled input); `AvailableHoursCalculator`; `AllocationSuggestionChecker` (every
  `RejectionReason`); `QuoteVerifier`, `EvidenceReducer`; `OriginTagPolicy`;
  `TaskGraphValidator`; `PlanRiskAnalyzer` (each FR-13 kind); every in-process tool;
  `ExternalToolGuard` (timeout, caps, call budget, name clash, error result, cancellation
  propagates; a URL argument with a host not on `AllowedUrlHosts`, with `http`, or with an empty
  allow-list gives an error result and the inner function is never called); verifiers (unknown
  evidence dropped; external URL not in a result of a call made in the same agent step
  dropped).
- **Agents.Tests (workflow, fake `IChatClient`)**: full run to checkpoint 1; resume with a
  decision in a new facade instance from a stored checkpoint; map with K = 3 and 7 chunks
  (empty slices); chunk failure then retry pass; schema repair once then fail; cycle repair;
  progress events in order; replan yields `AllocationRecomputed` before the explainer and
  reviewer output; Analyst receives no tools even when the source offers some; agents that do
  not accept external tools never call `IExternalToolSource`; no display names in inputs of
  external-tool agents; a failing external tool gives a `StepWarning` and a completed plan.
- **Application.Tests**: `StartPlanningRun` (no documents, active run), `DecideBlueprint`
  (unconfirmed Mandated swap, not awaiting), `ApplyAllocationSuggestion` (stale, creates a new
  version).
- **Infrastructure.Tests**: `EfPlanningCheckpointStore` returns nothing for another owner (two
  contexts, two owners); `ExternalToolsOptions` validation (unknown agent, agent not accepting
  external tools, non-HTTP URL, `AllowedUrlHosts` entry with a scheme or path, agent granted
  tools without a tool-calling endpoint); `McpExternalToolSource` filters by allow-list and
  passes the server's `AllowedUrlHosts` (with a fake MCP transport or a substituted catalog).
- **Api.IntegrationTests**: status codes and ProblemDetails for every v1 route in §3.3.
- **ArchitectureTests**: no `ModelContextProtocol*` in `src/Agents/**` (only
  `ReqMapper.Infrastructure` references it); `Microsoft.Agents.AI*` only in `ReqMapper.Agents`
  and `ReqMapper.Agents.Presentation` (the deck is a MAF Agent Skill), never in Abstractions,
  Application or Infrastructure; Application uses no `Microsoft.Extensions.AI` types (it gets
  them transitively through Abstractions, so the test checks types used, not references).
- **web**: progress view, external reference chips, suggestions apply / rejected list, numbers
  shown before streamed explanations, tool server status.

**Next release**: `OriginTagPolicy` (a precedent cannot yield Mandated or Preferred); item
building has no names; ranking order and minimum similarity; model mismatch excluded; knowledge
tables return nothing for another owner; cold start; precedent citation filtering; mark/unmark
reference (not configured); no `System.Numerics.Tensors` in `src/Agents/**`.

## 10. Work breakdown (v1, ordered; one owner each)

0. [ux-designer · design-user-flow / create-wireframe] `docs/ux/planning-run-and-allocation.md`:
   live run, checkpoint 1, allocation board with explanations and suggestions, streamed refresh
   after What-If, external reference chips, tool server status. Before the first UI step (8).
1. [ai-agent-engineer · configure-llm-provider] MAF API spike (fan-in method name, JSON
   checkpoint store type, `ResumeStreamingAsync`, `RequestPort` in a JSON checkpoint); add
   `Microsoft.Agents.AI*` to `Directory.Packages.props`. Before Day 4.
2. [ai-agent-engineer · add-maf-agent] Abstractions contracts and v1 ports of §3.1–3.2 (no MCP
   yet); `AgentNames`, `AgentDescriptor`, `AgentCatalog`. Day 4.
3. [backend-dev · add-domain-model] `PlanningRun`, `WorkflowCheckpoint`. Day 4.
4. [backend-dev · add-persistence] `EfPlanningCheckpointStore`, paged
   `EfRequirementsDocumentSource` (both in `Infrastructure/Agents/`). Day 4.
5. [ai-agent-engineer · add-workflow-checkpoint] Workflow factory, map fan-out/fan-in,
   reducer, architect + verifier, `RequestPort` checkpoint 1, facade. Day 4.
6. [backend-dev · add-use-case] `StartPlanningRun`, `DecideBlueprint`, `ResumeInterruptedRuns`,
   `PlanningJobWorker`. Day 4.
7. [backend-dev · add-api-endpoint] planning-run endpoints and SSE. Day 4.
8. [frontend-dev · add-angular-feature] run progress + checkpoint 1 (parallel with 5–7, from
   §3 and the UX spec). Day 4.
9. [ai-agent-engineer · add-agent-tool] `AvailableHoursCalculator`, `CapacityAllocator`,
   `AllocationSuggestionChecker`, `check_allocation_adjustment`; Task Decomposer + tools. Day 5.
10. [ai-agent-engineer · add-maf-agent] Resource Matcher explainer + `AllocationCommentaryVerifier`. Day 5.
11. [backend-dev · add-use-case] plan version 1 from `PlanProposal`; `ApplyAllocationSuggestion`
    and its endpoint. Day 5.
12. [ai-agent-engineer · add-maf-agent] `PlanRiskAnalyzer`, Gap & Risk Reviewer + verifier. Day 6.
13. [ai-agent-engineer · add-workflow-checkpoint] replan workflow for What-If, with
    `AllocationRecomputed` before the streamed explainer and reviewer. Day 7.
14. [ai-agent-engineer · add-agent-tool] `IExternalToolSource`, `ExternalToolGuard` (with the
    URL host allow-list), call ledger, descriptor rule, external citation checks in the
    verifiers. Day 8.
15. [backend-dev · add-persistence] `McpServerCatalog`, `McpExternalToolSource`,
    `ExternalToolsOptions` + validator (all in `Infrastructure/Agents/ExternalTools/`), health
    check, Microsoft Learn configuration; add `ModelContextProtocol.Core` to
    `Directory.Packages.props`. After the Microsoft Learn MCP terms review (ADR 0015). Day 8.
16. [backend-dev · add-api-endpoint] `GET /api/integrations/external-tools`. Day 8.
17. [frontend-dev · build-ui-component] explanations, suggestions (apply, rejected list),
    streamed refresh, external reference chips, tool server status. Days 5–8.
18. [test-engineer · write-backend-tests / test-agents-with-fake-llm / write-frontend-tests]
    gaps in §9, per day.
19. [docs-sync · update-codebase-tour / update-adr-index] after each day.

Day 9 is polish (old Day 8) and Day 10 the optional deck (old Day 9); neither changes this
design. Next-release work is listed in §7.

## 11. Risks and resolved questions

**Risks**
- MAF .NET names in this plan are taken from current docs; some (fan-in method, JSON store
  type, resume signature) differ between pages: spike first (step 1).
- A checkpoint resumes only with the same topology and stable agent IDs; changing K or adding an
  executor (for example the precedent retrievers next release) breaks paused runs (mitigation:
  K stored per run; a run that cannot resume fails with a clear message).
- Greedy allocation is not optimal; the user may see an unassigned task a person could fit
  (mitigation: suggestions and pins).
- MCP: prompt injection via results is contained, not eliminated; queries reach Microsoft;
  rate limits (Microsoft Learn documents 100 calls per minute).
- Cost: explainer and reviewer run again on every What-If.
- Resolved: our checkpoint port is `IPlanningCheckpointStore`, not `ICheckpointStore`, because
  MAF's `ICheckpointStore<TStoreObject>` would make the two hard to tell apart in
  `PortCheckpointStore`.

**Questions resolved at gate 1 (2026-11-27)**

| # | Question | Answer |
|---|---|---|
| 1 | Checkpoint 2 as app state (workflow ends at `PlanProposal`)? | Yes. The proposal is saved as plan v1. |
| 2 | Accepted suggestions applied only by the user, as a new version? | Yes. |
| 3 | All-or-nothing per task? | Yes. |
| 4 | Specialists first, keep multi-skilled people free? | Yes. |
| 5 | Which MCP servers for v1? | Microsoft Learn only. Context7 is not used. |
| 6 | HTTP-only MCP servers in v1? | Yes. stdio is out of scope. |
| 7 | External tools only for the Solution Architect and Gap & Risk Reviewer? | Yes. |
| 8 | End-of-life checks? | After v1, as a deterministic C# port, not MCP. |
| 9 | Knowledge base without raw document chunks? | Yes (next release). |
| 10 | Index only on "Use as reference project"? | Yes (next release). |
| 11 | Two labelled sample reference projects? | Yes, shipped with the knowledge base (next release). |
| 12 | Which endpoint serves embeddings? | A LiteLLM proxy entry with `Embeddings: true`; confirm `/v1/embeddings` with the OpenAI .NET SDK before RAG work. |
| 13 | Roadmap? | MCP is Day 8 in v1; polish Day 9; deck Day 10. Knowledge base deferred past v1. |
| 14 | Refresh explanations and review after a What-If change? | Yes, automatically and streamed, after the C# numbers show. |

No open questions block v1.

## 12. ADRs

- [0014 Deterministic planning workflow, C# assigns and the LLM explains](../adr/0014-deterministic-planning-workflow-with-csharp-allocation.md) (Accepted)
- [0015 External MCP tools through a host port](../adr/0015-external-mcp-tools-through-a-host-port.md) (Accepted)
- [0016 Knowledge base of reference projects](../adr/0016-knowledge-base-of-reference-projects.md) (Proposed, next release)

ADR 0011 is **not superseded**: 0016 extends it and narrows where retrieval may be used.

## Sources

- [MAF workflow edges](https://learn.microsoft.com/agent-framework/workflows/edges)
- [MAF human in the loop (RequestPort)](https://learn.microsoft.com/agent-framework/workflows/human-in-the-loop)
- [MAF checkpoints](https://learn.microsoft.com/agent-framework/workflows/checkpoints)
- [MAF checkpointing tutorial](https://learn.microsoft.com/agent-framework/tutorials/workflows/checkpointing-and-resuming)
- [MAF events](https://learn.microsoft.com/agent-framework/workflows/events)
- [MAF state](https://learn.microsoft.com/agent-framework/workflows/state)
- [MAF MCP tools](https://learn.microsoft.com/agent-framework/agents/tools/local-mcp-tools)
- [MCP C# SDK](https://github.com/modelcontextprotocol/csharp-sdk)
- [DelegatingAIFunction](https://learn.microsoft.com/dotnet/api/microsoft.extensions.ai.delegatingaifunction)
- [IEmbeddingGenerator](https://learn.microsoft.com/dotnet/ai/iembeddinggenerator)
- [Microsoft Learn MCP server](https://learn.microsoft.com/training/support/mcp)
