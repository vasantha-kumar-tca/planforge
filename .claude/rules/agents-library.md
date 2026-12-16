---
paths:
  - "src/Agents/**"
  - "tests/PlanForge.Agents*/**"
  - "src/App/PlanForge.Infrastructure/Agents/**"
  - "src/App/PlanForge.Infrastructure/Ai/**"
---

# Agents library: independence, layout, options

`src/Agents/` is a **reusable library family** meant to be published as NuGet packages and
plugged into any .NET host with `services.AddPlanForgeAgents()`. Design every type as if a team
you have never met will consume it. The approved design is
[the agentic architecture plan](../../docs/plans/agentic-architecture.md); decisions are in
ADR 0010 (endpoints and models), ADR 0014 (workflow, C# decides) and ADR 0015 (external tools).
Related rules: `agents-contracts.md` (names, facades, ports), `agents-workflow.md` (C# decides,
checkpoints, agent design), `external-tools.md` (MCP).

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
  - `PlanForgeAgentsOptions`.
  - `Knowledge/` comes with the knowledge base (next release, ADR 0016); do not add it in v1.
- Public surface: `AddPlanForgeAgents`, its options, and the facade implementations behind the
  Abstractions interfaces. Everything else is `internal`, including LLM-shaped agent outputs
  (`BlueprintProposal`, `AllocationCommentary`) and executor messages (`ChunkBatchRequest`).
  `RequirementsDigest` is the exception: it is public, as the evidence payload and a `PlanningUpdate`
  member. Internal records live in `Agents/<AgentName>/` or `Workflow/`. They
  serialise into checkpoints through an internal source-generated `JsonSerializerContext`, and
  tests reach them through `InternalsVisibleTo`.
- **Presentation**: the optional deck generator, its MAF skill (embedded `Skills/PlanDeck/SKILL.md`), a C# `DeckPlanner` and an in-code theme rendered with Open XML (ADR 0051).

## Options and registration

- One `PlanForgeAgentsOptions` class, bound by the host to the **`PlanForgeAgents`** section and
  validated with `ValidateOnStart`. It holds `MapParallelism`, `MapBatchSizePerWorker`,
  `MaxRepairAttempts` and `ExternalTools` (call timeout, max calls per step, argument and result
  caps). Shape: [plan §3.4](../../docs/plans/agentic-architecture.md#34-configuration-host-v1).
- Do not confuse it with `Llm:Agents` (model per agent, host) or `ExternalTools:Servers:<Name>`
  (MCP servers and tool allow-lists, host).
- `AddPlanForgeAgents` is idempotent (`TryAdd*`), registers only library types, and throws a
  clear message at startup if a required port is not registered.

## Testing

- Deterministic logic, tools, verifiers and `ExternalToolGuard`: pure unit tests.
- Agents and workflow: tests with a fake `IChatClient` returning canned structured responses, to
  verify prompt assembly, schema handling, tool calls, failure handling, checkpoint and resume.
  No test calls a real LLM or a real MCP server.
- Optional, manually run evaluation scenarios live in `tests/PlanForge.Agents.Evaluation`
  and are excluded from the default test run.
