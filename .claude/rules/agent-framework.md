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
you have never met will consume it.

## Independence (enforced by architecture tests)

- References allowed: Microsoft Agent Framework (`Microsoft.Agents.AI*`),
  `Microsoft.Extensions.AI.Abstractions`, and `Microsoft.Extensions.*.Abstractions`
  (DI, Options, Logging). Nothing from `src/App/`, no EF Core, no ASP.NET Core, no SQLite.
- The library never chooses an LLM provider. It resolves `IChatClient` from DI; the host
  registers GitHub Models, Ollama or Azure AI Foundry.
- Data the library needs from the host comes through **ports** declared in
  `ReqMapper.Agents.Abstractions` (e.g. `IResourcePoolSource`, `ICheckpointStore`). The host
  implements them as adapters in `ReqMapper.Infrastructure/Agents/`.
- The library has its own contract models (records in Abstractions). The host maps its domain
  entities to them. Do not share types across the boundary.

## Project roles

- **Abstractions**: contract records, port interfaces, workflow result types, the
  `IPlanningWorkflow` facade interface. No logic.
- **Agents**: one folder per agent (`SolutionArchitect/`, `TaskDecomposer/`,
  `ResourceMatcher/`, `GapReviewer/`), plus `Tools/`, `Workflow/`, `Prompts/`.
  Public surface: `AddReqMapperAgents`, its options, and implementations behind the facade.
  Everything else is `internal`.
- **Presentation**: the optional deck generator, its MAF skill (`SKILL.md`) and template.

## Agent design

- **Each agent has one job** and a typed input and output (records). Use structured output
  (JSON schema from the output record), never free-text parsing with regex.
- **Prompts are files**, not string literals: `Prompts/<AgentName>.md`, embedded resources,
  loaded through one `PromptLibrary` and overridable via options. Prompts describe role, inputs,
  output format, and rules; they never contain business arithmetic.
- **The LLM decides; tools verify.** Capacity checks, hour sums, skill matching scores,
  over-allocation detection are deterministic C# **tools** (`Tools/`), unit-tested without an
  LLM. Agents call tools; the workflow re-validates tool-checked invariants after each agent
  step and rejects outputs that break them.
- **Human checkpoints** are explicit workflow states. The workflow persists its state through
  `ICheckpointStore` and resumes from it; it never blocks a thread waiting for a human.
- **Honesty over completeness**: when no resource fits a task, the output says "unassigned" with
  a reason and a hiring/upskilling recommendation. Never force an assignment.
- Every agent step emits progress events (for live UI streaming) and OpenTelemetry activities
  with the agent name and step.

## Options and registration

- One `ReqMapperAgentsOptions` class, bound by the host, validated with `ValidateOnStart`.
- `AddReqMapperAgents` is idempotent (`TryAdd*`), registers only library types, and throws a
  clear message at startup if a required port is not registered.

## Testing

- Tools and workflow logic: pure unit tests.
- Agents: tests with a fake `IChatClient` returning canned structured responses, to verify
  prompt assembly, schema handling, tool calls and failure handling. No test calls a real LLM.
- Optional, manually run evaluation scenarios live in `tests/ReqMapper.Agents.Evaluation`
  and are excluded from the default test run.
