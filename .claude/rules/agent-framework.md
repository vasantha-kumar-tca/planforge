---
paths:
  - "src/Agents/**"
  - "tests/ReqMapper.Agents*/**"
  - "src/App/ReqMapper.Infrastructure/Agents/**"
  - "src/App/ReqMapper.Infrastructure/Ai/**"
---

# Agents library and Microsoft Agent Framework rules

`src/Agents/` is a **reusable library family** meant to be published as NuGet packages and
plugged into any .NET host with `services.AddReqMapperAgents()`. Design every type as if a team
you have never met will consume it. The approved design is
[the agentic architecture plan](../../docs/plans/agentic-architecture.md); decisions are in
ADR 0010 (endpoints and models), ADR 0014 (workflow, C# decides) and ADR 0015 (external tools).

## Independence (enforced by architecture tests)

- Nothing from `src/App/`, no EF Core, no ASP.NET Core, no PostgreSQL or Npgsql, no provider SDK.
- **Abstractions** references only `Microsoft.Extensions.AI.Abstractions` (for `AIFunction`)
  and `Microsoft.Extensions.*.Abstractions`. No MAF types.
- `Microsoft.Agents.AI*` (Microsoft Agent Framework) is referenced only by **Agents** and
  **Agents.Presentation** (and their tests). Other projects receive it transitively and use
  none of its types. The test checks direct `PackageReference`s and types used. No
  `PrivateAssets`: the packed library carries MAF as a NuGet dependency.
- **No `ModelContextProtocol*` anywhere in `src/Agents/**`.** The host owns MCP; the library
  only receives `AIFunction`s through `IExternalToolSource` (ADR 0015).
- The library never chooses an endpoint or model. Each agent resolves the keyed `IChatClient`
  registered under its name and falls back to the unkeyed default. The host builds those clients
  from OpenAI-compatible endpoint configuration, with structured-output adaptation per endpoint
  and a fallback chain per agent (ADR 0010). On-demand facades report no client as an outcome
  (`LlmNotConfigured`), never an exception; the resolver never uses `AnyKey` (ADR 0023).
- Structured output is an endpoint capability the host adapts; the library always requests it
  the same way and never branches on a provider or endpoint. It validates every response against
  its output record, whatever the endpoint's capabilities.
- The library has its own contract models (records in Abstractions). The host maps its domain
  entities to them. Do not share types across the boundary.

## Agents and descriptors

- **Agent names** are `AgentNames` constants in Abstractions, and also the configuration keys
  (`Llm:Agents:<AgentName>`, `ExternalTools:Servers:<Name>:Agents:<AgentName>`):
  `RequirementsAnalyst`, `SolutionArchitect`, `TaskDecomposer`, `ResourceMatcher`,
  `GapRiskReviewer`, `SkillAliasSuggester`, `WhatIfParser`, plus `Presentation`.
- Each agent has an `AgentDescriptor(string Name, bool RequiresToolCalling, bool
  AcceptsExternalTools)`, published through `AgentCatalog.All`. The host validates its
  configuration against the catalog and never declares these facts itself.
- `RequiresToolCalling` is true for `SolutionArchitect`, `TaskDecomposer` and `ResourceMatcher`.
- `AcceptsExternalTools` is true only for `SolutionArchitect` and `GapRiskReviewer`. The library
  never asks `IExternalToolSource` for any other agent. `RequirementsAnalyst` never gets any
  tool. Agents with external tools receive member IDs only, never display names.
- Catalogue of jobs, inputs and tools per agent:
  [plan §5](../../docs/plans/agentic-architecture.md#5-agent-and-tool-catalogues).

## Facades and ports (Abstractions)

- **Facades** (implemented by the library, called by Application): `IPlanningWorkflow`
  (`StartAsync`, `ResumeWithBlueprintDecisionAsync`, `ResumeAfterInterruptionAsync`,
  `IAsyncEnumerable<PlanningUpdate> RetryFailedRunAsync(PlanningRunId runId,
  CancellationToken cancellationToken)`, and `int TopologyVersion { get; }`), `IReplanningService`, `ISkillAliasSuggester`,
  `IWhatIfParser`, `IAllocationReviewer` (on-demand Resource Matcher review of a plan version:
  explanations and checked pin suggestions). Application never sees MAF types: the facade maps MAF events to
  `PlanningUpdate` records.
  `IPlanAllocator` is the exception: pure and model-free, `Allocate(AllocationRequest)` returns an
  `AllocationResult` and throws `ArgumentException` on an invalid request (no outcome enum).
- **Ports** (implemented by the host as adapters in `ReqMapper.Infrastructure/Agents/`):
  - `IResourcePoolSource`, `ISkillAliasSource`, `ISkillNameNormaliser`.
  - `IRequirementsDocumentSource`, paged: `CountChunksAsync` and
    `ReadChunksAsync(project, after, maxCount, ct)`, so a checkpoint can hold a position.
  - `IPlanningCheckpointStore` (`SaveAsync`, `FindAsync`, `FindLatestAsync`). It is not called
    `ICheckpointStore`, so it is never confused with MAF's `ICheckpointStore<T>`.
  - `IExternalToolSource.GetToolsAsync(agentName, ct)`, returning
    `ExternalTool(SourceName, AIFunction Function, AllowedUrlHosts)`. Optional: without a host
    registration the library uses the Null Object `NoExternalToolSource`.
- Signatures: [plan §3.1](../../docs/plans/agentic-architecture.md#31-ports-and-facades-abstractions).

## Project layout

- **Abstractions**: public contract records, `AgentNames`, `AgentDescriptor`,
  `AgentCatalog`, facades, ports, `PlanningUpdate`. No logic. A record is public here only if
  a facade, a port, `PlanningUpdate` or `PlanProposal` exposes it, directly or nested
  ([plan §3.2](../../docs/plans/agentic-architecture.md#32-records-public-contracts-and-internal-messages)).
- **Agents**:
  - `Workflow/` (workflow factories, facade, `PortCheckpointStore`, progress event), with
    `Workflow/Executors/` (one class per executor).
  - `Agents/<AgentName>/` (one folder per agent), plus `Agents/AgentStepRunner` (keyed client,
    structured output, schema validation, repair attempt, progress and activity).
  - `Prompts/<AgentName>.md`.
  - Deterministic logic by area: `Analysis/`, `Blueprint/`, `Matching/`, `Allocation/`,
    `Tasks/`, `Risk/`.
  - `Tools/`: thin in-process `AIFunction`s over that logic. `ExternalTools/`: the guard and
    the per-step call ledger.
  - `ReqMapperAgentsOptions`.
  - `Knowledge/` comes with the knowledge base (next release, ADR 0016); do not add it in v1.
- Public surface: `AddReqMapperAgents`, its options, and the facade implementations behind the
  Abstractions interfaces. Everything else is `internal`, including LLM-shaped agent outputs
  (`BlueprintProposal`, `AllocationCommentary`) and executor messages (`ChunkBatchRequest`).
  `RequirementsDigest` is the exception: it is public, as the evidence payload and a `PlanningUpdate`
  member. Internal records live in `Agents/<AgentName>/` or `Workflow/`. They
  serialise into checkpoints through an internal source-generated `JsonSerializerContext`, and
  tests reach them through `InternalsVisibleTo`.
- **Presentation**: the optional deck generator, its MAF skill (`SKILL.md`) and template.

## C# decides; the LLM proposes (ADR 0014)

- **C# decides anything that must be correct**: hours, capacity, matching, origin tags, pool
  counts, risks and assignments. `CapacityAllocator` makes every assignment.
- **The LLM proposes, explains and suggests.** C# checks every proposal in a verifier executor
  after the agent step; some checks are also exposed to the agent as tools.
- The `ResourceMatcher` only explains the allocation and suggests pins. Every suggestion is
  re-run through the allocator. A rejected one keeps its reason and the LLM is not asked again.
  An accepted one applies only when the user applies it, which creates a new plan version
  ([plan §4.4](../../docs/plans/agentic-architecture.md#44-matcher-boundary-including-a-rejected-suggestion)).
- **Honesty over completeness**: when no member fits a task, the result says "unassigned" with
  a reason and a hiring or upskilling recommendation. Never force an assignment.

## Orchestration and checkpoints (ADR 0014)

- The orchestration is a fixed, code-driven MAF workflow
  ([plan §4.1](../../docs/plans/agentic-architecture.md#41-executor-graph-v1)). There is no LLM
  supervisor.
- MAF checkpoints after every superstep; `PortCheckpointStore` persists them through
  `IPlanningCheckpointStore`.
- **Checkpoint 1** is a `RequestPort<BlueprintReviewRequest, BlueprintDecision>` pause.
  Approval resumes it in a new DI scope from the stored checkpoint. No thread blocks on a human.
- **Checkpoint 2** is app state: the workflow ends with a `PlanProposal`, which the app saves
  as plan version 1.
- **Resume** needs the same topology and executor IDs. K (map parallelism) is stored per run
  and agent IDs are the `AgentNames` constants. A run that cannot resume fails with "start a
  new run".
- **Retry**: a failed run can be retried from its latest checkpoint (`RetryPlanningRun`, queued
  to `PlanningJobWorker`). A topology mismatch is never retried; it gets the same "start a new
  run" answer.
- **Pruning**: checkpoint pruning (keep the latest plus checkpoint 1) is the host adapter's job
  inside `SaveAsync`. Deleting a run's checkpoints goes through the host's run repository. The
  library port stays `SaveAsync`/`FindAsync`/`FindLatestAsync`.
- Every executor emits progress events (for live UI streaming) and an OpenTelemetry activity
  with the agent name and stage.

## External tools (ADR 0015)

`ExternalTools/ExternalToolGuard` (a `DelegatingAIFunction`) wraps every external tool. It:

- names the tool `<source>_<tool>` and rejects names that clash with in-process tools;
- caps argument and result length;
- applies a per-call timeout and a per-agent-step call budget;
- accepts URL arguments only over `https` and only to hosts in `AllowedUrlHosts` (exact,
  case-insensitive; an empty list rejects every URL);
- returns results in a delimited block marked as external;
- turns a failure or timeout into a tool error result and records it in the step's
  `ExternalToolCallLedger`, so the run continues; the guard itself emits nothing;
- lets caller cancellation propagate;
- logs and traces each call (full arguments only at Debug level).

`AgentStepRunner` creates one ledger per agent step. After the agent call it reads the ledger.
If any external call failed, the executor emits one warning per step through its workflow
context, which the facade maps to `StepWarning`. Citation verifiers read the same ledger.

What external results may do:

- A verifier keeps an `ExternalReference` only if its tool was called in the same agent step and
  the URL appeared in that call's result.
- External results never set a tag, pool count, estimate sum or assignment.

## Agent design

- **Each agent has one job** and a typed input and output (records). Use structured output
  (JSON schema from the output record), never free-text parsing with regex.
- **Prompts are files**, not string literals: `Prompts/<AgentName>.md`, embedded resources,
  loaded through one `PromptLibrary` and overridable via options. Prompts describe role, inputs,
  output format, and rules; they never contain business arithmetic.
- Requirements text, MCP results and anything else from outside is untrusted data, placed in
  delimited blocks in the user message.

## Options and registration

- One `ReqMapperAgentsOptions` class, bound by the host to the **`ReqMapperAgents`** section and
  validated with `ValidateOnStart`. It holds `MapParallelism`, `MapBatchSizePerWorker`,
  `MaxRepairAttempts` and `ExternalTools` (call timeout, max calls per step, argument and result
  caps). Shape: [plan §3.4](../../docs/plans/agentic-architecture.md#34-configuration-host-v1).
- Do not confuse it with `Llm:Agents` (model per agent, host) or `ExternalTools:Servers:<Name>`
  (MCP servers and tool allow-lists, host).
- `AddReqMapperAgents` is idempotent (`TryAdd*`), registers only library types, and throws a
  clear message at startup if a required port is not registered.

## Testing

- Deterministic logic, tools, verifiers and `ExternalToolGuard`: pure unit tests.
- Agents and workflow: tests with a fake `IChatClient` returning canned structured responses, to
  verify prompt assembly, schema handling, tool calls, failure handling, checkpoint and resume.
  No test calls a real LLM or a real MCP server.
- Optional, manually run evaluation scenarios live in `tests/ReqMapper.Agents.Evaluation`
  and are excluded from the default test run.
