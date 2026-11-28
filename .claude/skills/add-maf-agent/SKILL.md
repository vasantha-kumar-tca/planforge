---
name: add-maf-agent
description: Recipe for an agent in the ReqMapper agents library (src/Agents) with Microsoft Agent Framework - contracts, prompt, tools, registration, workflow wiring, fake-IChatClient tests.
context: fork
agent: ai-agent-engineer
---

# Add an agent to the agents library

## Task

$ARGUMENTS

Example: `ResourceMatcher`. Replace names. Check current MAF docs for any API you are unsure of.

## 1. Contracts: `ReqMapper.Agents.Abstractions`

- Add the name to `AgentNames` and `AgentDescriptor(Name, RequiresToolCalling,
  AcceptsExternalTools)` to `AgentCatalog.All`. `AcceptsExternalTools` stays false unless an ADR
  says otherwise (ADR 0015).
- Only records a facade, port, `PlanningUpdate` or `PlanProposal` exposes (directly or nested) go
  here: public immutable records with XML docs, library contract types only, never host types.
- The agent's LLM-shaped output is **internal**, in `ReqMapper.Agents/Agents/ResourceMatcher/`
  (e.g. `AllocationCommentary`), registered in the internal source-generated
  `JsonSerializerContext` so it serialises into checkpoints. Agents with external tools get
  member IDs, never display names.
- Host data needs a **port** interface (e.g. `IResourcePoolSource`) with minimum members,
  documented; note in the package README that hosts must implement it.

## 2. Deterministic logic and tools

- Logic lives in its area folder (`Matching/`, `Allocation/`, `Tasks/`, `Risk/`): one
  `internal sealed` class per rule, pure, with an interface if the agent depends on it (e.g.
  `ICapacityCalculator`).
- Expose to the agent as an `AIFunction` through a thin adapter in `Tools/` that validates
  arguments and returns structured results or clear errors.
- Exhaustive unit tests in `tests/ReqMapper.Agents.Tests/` (logic per area, adapters in `Tools/`).

## 3. Prompt: `ReqMapper.Agents/Prompts/ResourceMatcher.md`

- Sections: Role, Inputs, Tools and when to call them, Output format (refers to the JSON schema),
  Rules (e.g. "explain only assignments in the allocation; to propose a change, suggest a pin and
  check it with `check_allocation_adjustment` first").
- Embedded resource (`<EmbeddedResource Include="Prompts\*.md" />`), loaded via the prompt
  library, overridable through `ReqMapperAgentsOptions`.

## 4. The agent: `ReqMapper.Agents/Agents/ResourceMatcher/`

- `ResourceMatcherAgent.cs` (`internal sealed`) builds the MAF agent from the keyed `IChatClient`,
  prompt and tools, `ChatClientAgentOptions.Id` = the `AgentNames` constant (stable IDs keep
  checkpoints resumable). Run through `Agents/AgentStepRunner`: structured output typed as
  `AllocationCommentary`, schema validation, one repair attempt, progress and an OpenTelemetry
  activity named after the agent. Still invalid after repair goes to `RunFailure`; the run can be
  retried (`add-workflow-checkpoint`).
- C# decides (ADR 0014): a verifier executor after the agent (`AllocationCommentaryVerifier`)
  re-checks every invariant and drops or rejects what breaks them. The agent never changes a
  number, tag or assignment.

## 5. Registration and workflow

Register the agent and tools in `ServiceCollectionExtensions.AddReqMapperAgents` with `TryAdd*`.
Add the executor and verifier to `Workflow/Executors/` and the graph (`add-workflow-checkpoint`).

## 6. Tests: `tests/ReqMapper.Agents.Tests/Agents/ResourceMatcher/`

Fake `IChatClient` with canned structured responses (valid, invalid JSON, invariant-breaking):
prompt assembly, tool invocation, failure handling. No real LLM.

## 7. Host side and verify

A new port needs an adapter in `src/App/ReqMapper.Infrastructure/Agents/` (ask `backend-dev` or
do it if you own the step). `dotnet build ReqMapper.slnx` and `dotnet test --solution
ReqMapper.slnx` green; update the package README if registration or ports changed.
