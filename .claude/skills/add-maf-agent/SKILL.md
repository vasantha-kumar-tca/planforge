---
name: add-maf-agent
description: Use when adding an agent to src/Agents with Microsoft Agent Framework (contracts, prompt, tools, registration, workflow wiring, tests).
---

# Add an agent to the agents library

Example: `ResourceMatcher`. Replace names. Check current MAF docs for any API you are unsure of.

## 1. Contracts: `PlanForge.Agents.Abstractions`

Name in `AgentNames`, descriptor in `AgentCatalog.All` (`AcceptsExternalTools` false unless an
ADR says so); only facade/port-exposed records here; LLM-shaped output stays internal and in the
`JsonSerializerContext`; host data through a documented port. Detail:
[reference/contracts-and-agent.md](reference/contracts-and-agent.md).

## 2. Deterministic logic and tools

- Logic lives in its area folder (`Matching/`, `Allocation/`, `Tasks/`, `Risk/`): one
  `internal sealed` class per rule, pure, with an interface if the agent depends on it (e.g.
  `ICapacityCalculator`).
- Expose to the agent as an `AIFunction` through a thin adapter in `Tools/` that validates
  arguments and returns structured results or clear errors.
- Exhaustive unit tests in `tests/PlanForge.Agents.Tests/` (logic per area, adapters in `Tools/`).

## 3. Prompt: `PlanForge.Agents/Prompts/ResourceMatcher.md`

- Sections: Role, Inputs, Tools and when to call them, Output format (refers to the JSON schema),
  Rules (e.g. "explain only assignments in the allocation; to propose a change, suggest a pin and
  check it with `check_allocation_adjustment` first").
- Embedded resource (`<EmbeddedResource Include="Prompts\*.md" />`), loaded via the prompt
  library, overridable through `PlanForgeAgentsOptions`.

## 4. The agent: `PlanForge.Agents/Agents/ResourceMatcher/`

`internal sealed` agent from the keyed `IChatClient`, prompt and tools, `Id` = the `AgentNames`
constant, run through `AgentStepRunner` (structured output, one repair, then `RunFailure`). A C#
verifier executor re-checks every invariant (ADR 0014); the agent never changes a number, tag or
assignment. Detail: [reference/contracts-and-agent.md](reference/contracts-and-agent.md).

## 5. Registration and workflow

Register the agent and tools in `ServiceCollectionExtensions.AddPlanForgeAgents` with `TryAdd*`.
Add the executor and verifier to `Workflow/Executors/` and the graph (`add-workflow-checkpoint`).

## 6. Tests: `tests/PlanForge.Agents.Tests/Agents/ResourceMatcher/`

Fake `IChatClient` with canned structured responses (valid, invalid JSON, invariant-breaking):
prompt assembly, tool invocation, failure handling. No real LLM.

## 7. Host side and verify

A new port needs an adapter in `src/App/PlanForge.Infrastructure/Agents/` (you own it:
add it in the same brief). `dotnet build PlanForge.slnx` and `dotnet test --solution
PlanForge.slnx` green; update the package README if registration or ports changed.
