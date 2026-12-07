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
ReqMapper.Api ──► ReqMapper.Application ──► ReqMapper.Application.Contracts ──► ReqMapper.Domain
      │                                          ▲        │
      ▼                                          │        ▼
ReqMapper.Infrastructure ────────────────────────┘   ReqMapper.Agents.Abstractions ◄── ReqMapper.Agents
 (implements ports, never references Application)                                   ◄── ReqMapper.Agents.Presentation
```

| Project | May reference (ReqMapper only) |
|---|---|
| Agents.Abstractions | nothing |
| Agents, Agents.Presentation | Agents.Abstractions |
| Domain | nothing |
| Application.Contracts | Domain, Agents.Abstractions |
| Application | Application.Contracts, Domain, Agents.Abstractions |
| Infrastructure | Application.Contracts, Domain, Agents, Agents.Abstractions, Agents.Presentation (never Application; ADR 0038) |
| Api | Application, Infrastructure, Application.Contracts, Domain (only the `ReqMapper.Domain.Results` namespace: `Result`, `Result<T>`, `ResultError`, `ErrorType`; ADR 0021) |

`tests/ReqMapper.ArchitectureTests` enforces this table. Changing the table needs an ADR and an
update to `DependencyRuleTests`, in the same change.

### Third-party placement

| Package family | Rule |
|---|---|
| `Microsoft.Agents.AI*` (Agent Framework) | Referenced only by Agents and Agents.Presentation (and their tests). Others get it transitively and use none of its types; the test checks direct `PackageReference`s and types used. No `PrivateAssets`: the package carries MAF as a dependency. |
| `ModelContextProtocol*` (MCP client) | Only in Infrastructure, code in `Infrastructure/Agents/ExternalTools/`. Never in `src/Agents/**` (ADR 0015). |
| `Microsoft.Extensions.AI` types | Application uses none. It gets the package transitively through Abstractions, so the test checks types used, not references. |
| Application.Contracts packages | No package references. No EF Core, Npgsql, ASP.NET Core or Microsoft.Extensions.AI provider packages or types (ADR 0038); the architecture tests enforce it. |
| `Npgsql*` / `Npgsql.EntityFrameworkCore.PostgreSQL` (PostgreSQL provider) | Only Infrastructure references the provider. `Microsoft.EntityFrameworkCore.Design` goes in the Api with `PrivateAssets="all"`. The Api uses no EF Core types. `DependencyRuleTests` enforces it in the step 5 rework (ADR 0019). |
| `PdfPig`, `DocumentFormat.OpenXml*` (document text extraction) | Referenced only by Infrastructure (and test projects, e.g. `tests/ReqMapper.Testing.Documents`); production code lives in `Infrastructure/Documents/`. No other assembly uses `UglyToad.PdfPig*` or `DocumentFormat.OpenXml*` types; `DependencyRuleTests` enforces it (ADR 0011). |

Abstractions references `Microsoft.Extensions.AI.Abstractions` (for `AIFunction`), and no MAF.
These three rules are owed to `DependencyRuleTests`: the test update lands with the first code
step that adds these packages ([plan §9](../../docs/plans/agentic-architecture.md#9-tests)), not
with this docs change.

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
  facades (`ISkillAliasSuggester`, `IWhatIfParser`, `ISkillHolderCounter`, `IAllocationReviewer`: on-demand Resource Matcher review of a plan version: explanations and checked pin suggestions) directly and queue
  planning jobs for `PlanningJobWorker` (ADR 0023). Facades return an outcome enum; Application
  maps it to a `Result` (`ErrorType.Unavailable` → 503 with a `code` extension).
  `IPlanAllocator` is the exception: pure and model-free, `Allocate(AllocationRequest)` returns an
  `AllocationResult` and throws `ArgumentException` on an invalid request, so there is no outcome enum.
- **Agents library**: see `.claude/rules/agent-framework.md`.

## Cross-cutting decisions

- **Errors**: expected business failures return a `Result`/`Result<T>` from the use case; the
  endpoint maps it to an RFC 7807 `ProblemDetails` response. Exceptions are for the unexpected.
- **Validation**: at the application boundary (use case input), not in endpoints or entities'
  setters. Domain invariants are enforced in domain constructors/methods.
- **Configuration**: strongly typed options classes bound with `ValidateOnStart()`.
  No `IConfiguration["key"]` lookups outside composition code.
- **Time and IDs**: inject `TimeProvider`; never call `DateTime.Now`/`UtcNow` directly.
- **LLM access**: only through `Microsoft.Extensions.AI.IChatClient` (ADR 0003), registered in
  Infrastructure. The host knows only generic OpenAI-compatible endpoints (`Llm:Endpoints:<Name>`:
  `BaseUrl`, `ApiKey`) and named model profiles (`Llm:Models:<Profile>`: `Endpoint`, `ModelId`,
  `StructuredOutput`, `ToolCalling`). `Llm:Default` and `Llm:Agents:<Agent>` name a profile plus
  ordered `Fallbacks` profiles, exposed as a keyed `IChatClient` per agent name. Everything is
  checked in `appsettings.json` except the `ApiKey` (user secrets / `.env.llm`). No key = not
  configured (starts, warns). No class, enum or branch is named after a provider.
  ADRs 0010, 0030.
- **C# decides; the LLM proposes** (ADR 0014): hours, capacity, matching, tags, pool counts,
  risks and assignments are deterministic C# in the agents library. Rules:
  `.claude/rules/agent-framework.md`.
- **External tools (MCP)** (ADR 0015): only Streamable HTTP servers configured under
  `ExternalTools:Servers:<Name>` (`Url`, optional `ApiKeyHeader` (a secret, never logged),
  `ConnectTimeout`, `AllowedUrlHosts`, `Agents:<AgentName>: [tools]`). v1 has one server,
  Microsoft Learn, and the feature is off until configured. Startup fails when:
  - `ExternalTools` names an unknown agent, or an agent whose `AgentDescriptor` does not accept
    external tools;
  - it grants tools to an agent with no `ToolCalling: true` profile in its `Llm` chain, even if
    the agent does not require tool calling (GapRiskReviewer);
  - a server `Url` is missing or not `http`/`https` (so stdio fails), or an `AllowedUrlHosts`
    entry contains a scheme or path.

  A listed tool the server does not offer is only logged. The `Llm` startup checks are in the
  `configure-llm-provider` skill.

## Changing the architecture

Any new project, new dependency between projects, new third-party package, or a departure from
these rules needs an ADR (`write-adr` skill) and the `solution-architect` subagent's design first.
