---
paths:
  - "src/Agents/ReqMapper.Agents.Abstractions/**"
  - "src/Agents/ReqMapper.Agents/Agents/**"
  - "src/Agents/ReqMapper.Agents/Workflow/**"
  - "src/Agents/ReqMapper.Agents/ServiceCollectionExtensions.cs"
  - "src/App/ReqMapper.Infrastructure/Agents/**"
  - "src/App/ReqMapper.Infrastructure/Ai/**"
  - "tests/ReqMapper.Agents*/**"
---

# Agents library: agent names, descriptors, facades and ports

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
