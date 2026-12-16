---
paths:
  - "src/App/**"
  - "tests/PlanForge.Domain.Tests/**"
  - "tests/PlanForge.Application*/**"
  - "tests/PlanForge.Infrastructure.Tests/**"
  - "tests/PlanForge.Api.IntegrationTests/**"
  - "tests/PlanForge.ArchitectureTests/**"
  - "docs/architecture.md"
  - "docs/plans/**"
---

# App layers: what goes where

Layer table and package placement: `architecture.md`.

## What goes where

- **Domain**: entities, value objects, enums, domain rules and invariants (e.g. a resource
  cannot have negative capacity). Pure C#. No EF attributes, no DI, no logging, no async I/O.
- **Application.Contracts**: what crosses the Application/Infrastructure boundary, as
  `<Category>/<Feature>/` (namespace follows folders; ADR 0038). `Repositories/`: database ports
  (`I*Repository`, `I*Store`) and types a repository returns. `Services/`: every other outbound
  port (schedulers, progress feeds, file store, text extractor, `ICurrentUser`, LLM status).
  `Handlers/`: one-method inbound ports (`I*Handler`) the Infrastructure hosted workers call.
  `Models/`: records crossing the boundary, including their commands.
- **Application**: `Services/<Feature>/` (use case handlers, validators, log classes, flat),
  `Models/<Feature>/` (requests, responses, mappings), `Helpers/<Feature>/` (non-use-case logic,
  one extra level allowed). Each use case is a class with one public method
  (`Handle`/`ExecuteAsync`). Ports live in Contracts, not here. Handlers the hosted workers call
  implement their `Handlers/` port and are registered under it. No mediator library: use cases are
  injected and called directly so the call graph is easy to follow.
- **Infrastructure**: EF Core `DbContext` (PostgreSQL through Npgsql), entity configurations (Fluent API, never attributes
  on Domain types), repositories, the per-agent `IChatClient` setup (endpoints and middleware),
  and **adapters** that implement the agents library's ports using this app's data:
  - `Agents/` holds `EfResourcePoolSource`, `EfSkillAliasSource`,
    `EfRequirementsDocumentSource` and `EfPlanningCheckpointStore`, each named
    `Ef<port name without I>`.
  - `Agents/ExternalTools/` holds the MCP adapters: `McpServerCatalog`, `McpExternalToolSource`,
    `ExternalToolsOptions` and its validator.
  - `PlanningJobWorker` is a `BackgroundService` that runs the planning workflow for queued jobs.
- **Api**: minimal API endpoints grouped per feature in `Endpoints/<Feature>/`, one static
  `Map<Feature>Endpoints` extension per feature, registered explicitly in
  `EndpointRouteBuilderExtensions`. Endpoints translate HTTP ↔ use case and nothing else.
  The Api never calls agents. Endpoints call use cases; use cases call on-demand Abstractions
  facades (`ISkillAliasSuggester`, `IWhatIfParser`, `ISwapSuggester` (swap alternatives; the use
  case adds pool holder counts via `ISkillHolderCounter`), `IBlueprintAdvisor` (blueprint
  discussion: answer and checked changes; holder counts come from the facade, ADR 0055),
  `ISkillHolderCounter`, `IAllocationReviewer`: on-demand Resource Matcher review of a plan
  version: explanations and checked pin suggestions) directly and queue
  planning jobs for `PlanningJobWorker` (ADR 0023). Facades return an outcome enum; Application
  maps it to a `Result` (`ErrorType.Unavailable` → 503 with a `code` extension).
  `IPlanAllocator` is the exception: pure and model-free, `Allocate(AllocationRequest)` returns an
  `AllocationResult` and throws `ArgumentException` on an invalid request, so there is no outcome enum.
- **Agents library**: see `.claude/rules/agents-library.md`.
