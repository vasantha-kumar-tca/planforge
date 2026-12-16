---
paths:
  - "src/**"
  - "tests/**"
  - "docs/architecture.md"
  - "docs/adr/**"
  - "docs/plans/**"
  - "Directory.Packages.props"
  - "Directory.Build.props"
  - "global.json"
  - "compose.yaml"
  - "*.slnx"
---

# Architecture rules

Applies to source, tests, architecture docs and build files. The full picture with diagrams is in `docs/architecture.md`.

## Layers and allowed dependencies

```
      ··· Api ··► Domain.Results only (ADR 0021) ···
      ·                                            ▼
PlanForge.Api ──► PlanForge.Application ──► PlanForge.Application.Contracts ──► PlanForge.Domain
      │                                          ▲        │
      ▼                                          │        ▼
PlanForge.Infrastructure ────────────────────────┘   PlanForge.Agents.Abstractions ◄── PlanForge.Agents
 (implements ports, never references Application)                                   ◄── PlanForge.Agents.Presentation
```

| Project | May reference (PlanForge only) |
|---|---|
| Agents.Abstractions | nothing |
| Agents, Agents.Presentation | Agents.Abstractions |
| Domain | nothing |
| Application.Contracts | Domain, Agents.Abstractions |
| Application | Application.Contracts, Domain, Agents.Abstractions |
| Infrastructure | Application.Contracts, Domain, Agents, Agents.Abstractions, Agents.Presentation (never Application; ADR 0038) |
| Api | Application, Infrastructure, Application.Contracts, Domain (only the `PlanForge.Domain.Results` namespace: `Result`, `Result<T>`, `ResultError`, `ErrorType`; ADR 0021) |

`tests/PlanForge.ArchitectureTests` enforces this table. Changing the table needs an ADR and an
update to `DependencyRuleTests`, in the same change.

### Third-party placement

| Package family | Rule |
|---|---|
| `Microsoft.Agents.AI*` (Agent Framework) | Referenced only by Agents and Agents.Presentation (and their tests). Others get it transitively and use none of its types; the test checks direct `PackageReference`s and types used. No `PrivateAssets`: the package carries MAF as a dependency. |
| `ModelContextProtocol*` (MCP client) | Only in Infrastructure, code in `Infrastructure/Agents/ExternalTools/`. Never in `src/Agents/**` (ADR 0015). |
| `Microsoft.Extensions.AI` types | Application uses none. It gets the package transitively through Abstractions, so the test checks types used, not references. |
| Application.Contracts packages | No package references. No EF Core, Npgsql, ASP.NET Core or Microsoft.Extensions.AI provider packages or types (ADR 0038); the architecture tests enforce it. |
| `Npgsql*` / `Npgsql.EntityFrameworkCore.PostgreSQL` (PostgreSQL provider) | Only Infrastructure references the provider. `Microsoft.EntityFrameworkCore.Design` goes in the Api with `PrivateAssets="all"`. The Api uses no EF Core types. `DependencyRuleTests` enforces it in the step 5 rework (ADR 0019). |
| `PdfPig`, `DocumentFormat.OpenXml*` (document text extraction; deck rendering) | `DocumentFormat.OpenXml*`: Infrastructure (`Infrastructure/Documents/`, text extraction) and Agents.Presentation (deck rendering), plus test projects (e.g. `tests/PlanForge.Testing.Documents`). `PdfPig` (`UglyToad.PdfPig*`): Infrastructure only (and test projects). Agents and Agents.Abstractions use neither; `DependencyRuleTests` enforces it (ADR 0011, ADR 0051). |
| `OpenTelemetry*` (`Extensions.Hosting`, `Exporter.OpenTelemetryProtocol`) | Referenced only by `PlanForge.Api`; no other assembly uses `OpenTelemetry*` types. Libraries (Agents, Application, Infrastructure) emit spans with the built-in `System.Diagnostics.ActivitySource`. `DependencyRuleTests` enforces it (ADR 0048). |

Abstractions references `Microsoft.Extensions.AI.Abstractions` (for `AIFunction`), and no MAF.
These three rules are owed to `DependencyRuleTests`: the test update lands with the first code
step that adds these packages ([plan §9](../../docs/plans/agentic-architecture.md#9-tests)), not
with this docs change.

## Where code goes

App layers (Domain, Contracts, Application, Infrastructure, Api): `app-layers.md`. Agents library: `agents-library.md`.

## Cross-cutting decisions

- **Errors**: expected business failures return a `Result`/`Result<T>` from the use case; the
  endpoint maps it to an RFC 7807 `ProblemDetails` response. Exceptions are for the unexpected.
- **Validation**: at the application boundary (use case input), not in endpoints or entities'
  setters. Domain invariants are enforced in domain constructors/methods.
- **Configuration**: strongly typed options classes bound with `ValidateOnStart()`.
  No `IConfiguration["key"]` lookups outside composition code.
- **Time and IDs**: inject `TimeProvider`; never call `DateTime.Now`/`UtcNow` directly.
- **LLM access** (ADRs 0003, 0010, 0030): `llm-endpoints.md`.
- **C# decides; the LLM proposes** (ADR 0014): `agents-workflow.md`.
- **External tools (MCP)** (ADR 0015): `external-tools.md`.

## Changing the architecture

Any new project, new dependency between projects, new third-party package, or a departure from
these rules needs an ADR (`write-adr` skill) and the `architect` agent's design first.
