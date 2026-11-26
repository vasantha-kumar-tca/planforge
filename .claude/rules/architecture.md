# Architecture rules

Applies to all code. The full picture with diagrams is in `docs/architecture.md`.

## Layers and allowed dependencies

```
ReqMapper.Api ──► ReqMapper.Application ──► ReqMapper.Domain
      │                    │
      ▼                    ▼
ReqMapper.Infrastructure   ReqMapper.Agents.Abstractions ◄── ReqMapper.Agents
 (implements ports, wires everything)                    ◄── ReqMapper.Agents.Presentation
```

| Project | May reference (ReqMapper only) |
|---|---|
| Agents.Abstractions | nothing |
| Agents, Agents.Presentation | Agents.Abstractions |
| Domain | nothing |
| Application | Domain, Agents.Abstractions |
| Infrastructure | Application, Domain, Agents, Agents.Abstractions, Agents.Presentation |
| Api | Application, Infrastructure |

`tests/ReqMapper.ArchitectureTests` enforces this table. Changing the table needs an ADR and an
update to `DependencyRuleTests`, in the same change.

## What goes where

- **Domain**: entities, value objects, enums, domain rules and invariants (e.g. a resource
  cannot have negative capacity). Pure C#. No EF attributes, no DI, no logging, no async I/O.
- **Application**: one folder per feature (`ResourcePool/`, `Planning/`). Each use case is a
  class with one public method (`Handle`/`ExecuteAsync`), its request/response DTOs, and its
  validator. Ports for persistence (`IResourceRepository`) are declared here. No mediator library:
  use cases are injected and called directly so the call graph is easy to follow.
- **Infrastructure**: EF Core `DbContext`, entity configurations (Fluent API, never attributes
  on Domain types), repositories, the `IChatClient` provider, and **adapters** that implement the
  agents library's ports using this app's data.
- **Api**: minimal API endpoints grouped per feature in `Endpoints/<Feature>/`, one static
  `Map<Feature>Endpoints` extension per feature, registered explicitly in
  `EndpointRouteBuilderExtensions`. Endpoints translate HTTP ↔ use case and nothing else.
- **Agents library**: see `.claude/rules/agent-framework.md`.

## Cross-cutting decisions

- **Errors**: expected business failures return a `Result`/`Result<T>` from the use case; the
  endpoint maps it to an RFC 7807 `ProblemDetails` response. Exceptions are for the unexpected.
- **Validation**: at the application boundary (use case input), not in endpoints or entities'
  setters. Domain invariants are enforced in domain constructors/methods.
- **Configuration**: strongly typed options classes bound with `ValidateOnStart()`.
  No `IConfiguration["key"]` lookups outside composition code.
- **Time and IDs**: inject `TimeProvider`; never call `DateTime.Now`/`UtcNow` directly.
- **LLM access**: only through `Microsoft.Extensions.AI.IChatClient`, registered in
  Infrastructure. Switching GitHub Models ↔ Ollama ↔ Azure AI Foundry is configuration only.

## Changing the architecture

Any new project, new dependency between projects, new third-party package, or a departure from
these rules needs an ADR (`write-adr` skill) and the `solution-architect` subagent's design first.
