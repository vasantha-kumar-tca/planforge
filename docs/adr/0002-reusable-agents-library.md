# 0002. Agents as a reusable, host-independent library

- **Status**: Accepted
- **Date**: 2026-11-26

## Context

The planning agents (architect, decomposer, matcher, gap reviewer, presentation) may later be
used by other .NET projects. They should be usable by registering them in any host's service
container, without bringing ReqMapper's database, web layer or domain model along.

## Decision

We put the agents in a separate library family under `src/Agents/`, packable as NuGet:

- `ReqMapper.Agents.Abstractions`: contract records and **ports** (interfaces such as
  `IResourcePoolSource`, `ICheckpointStore`) that the host implements.
- `ReqMapper.Agents`: the Microsoft Agent Framework agents, deterministic tools, prompts and
  workflow; registered with `services.AddReqMapperAgents()`.
- `ReqMapper.Agents.Presentation`: the optional deck add-on, separate so hosts that do not need
  PowerPoint do not take its dependency.

The library depends only on Microsoft Agent Framework and `Microsoft.Extensions.*`
abstractions. The host supplies the `IChatClient` and adapters for the ports (in ReqMapper:
`ReqMapper.Infrastructure/Agents/`). The application maps its domain types to the library's
contract types. The library stays in this repository until it is extracted.

## Alternatives considered

- **Agents inside Infrastructure**: simpler, but couples agents to EF Core and the app's
  domain; reuse would require a rewrite.
- **Library shares the app's Domain project**: avoids mapping, but every host would have to
  adopt ReqMapper's domain model.

## Consequences

- Positive: reusable as packages; agents are testable with a fake `IChatClient` and in-memory
  ports; a clear seam for demos.
- Negative: contract types duplicate some domain concepts; mapping code in Infrastructure.
- Enforcement: `DependencyRuleTests` (allow-list, and no ASP.NET Core / EF Core / SQLite in the
  library); public API XML docs required by the build; `.claude/rules/agent-framework.md`.
