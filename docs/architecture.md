# Architecture

PlanForge is a **Clean Architecture** ASP.NET Core application plus a **separately packaged
agents library**. The agents library knows nothing about this application, so it can be reused
in any .NET host by registering it in the service container.

## Projects and dependencies

```mermaid
flowchart LR
    subgraph App["PlanForge application (src/App)"]
        Api["PlanForge.Api<br/>minimal API endpoints<br/>composition root"]
        Application["PlanForge.Application<br/>use cases (Services), Models, Helpers"]
        Contracts["PlanForge.Application.Contracts<br/>ports: Repositories, Services, Handlers;<br/>boundary Models"]
        Domain["PlanForge.Domain<br/>entities, rules"]
        Infrastructure["PlanForge.Infrastructure<br/>EF Core + PostgreSQL, ingestion and planning workers,<br/>IChatClient per agent, agent port adapters"]
    end
    subgraph Lib["Reusable agents library (src/Agents), NuGet packages"]
        Abstractions["PlanForge.Agents.Abstractions<br/>contracts, ports, on-demand facades"]
        Agents["PlanForge.Agents<br/>MAF agents, tools, workflow"]
        Presentation["PlanForge.Agents.Presentation<br/>optional .pptx add-on"]
    end
    Web["src/web<br/>Angular"] -- "HTTP /api" --> Api
    Api --> Application
    Api --> Contracts
    Api --> Infrastructure
    Api -. "Domain.Results only (ADR 0021)" .-> Domain
    Application --> Contracts
    Application --> Domain
    Application --> Abstractions
    Contracts --> Domain
    Contracts --> Abstractions
    Infrastructure --> Contracts
    Infrastructure --> Domain
    Infrastructure --> Agents
    Infrastructure --> Presentation
    Agents --> Abstractions
    Presentation --> Abstractions
```

Arrows point from a project to what it depends on; a dotted arrow is a limited or not yet used
dependency. There is no arrow from Infrastructure to Application. The rules (enforced by
`tests/PlanForge.ArchitectureTests`, see
[ADR 0038](adr/0038-application-contracts-project-and-category-feature-layout.md)):

- **Domain** depends on nothing. Business rules live here.
- **Application.Contracts** is the boundary between Application and Infrastructure. It depends
  on Domain and Agents.Abstractions, and on no package: no EF Core, Npgsql, ASP.NET Core or
  `Microsoft.Extensions.AI` provider package. Application owns it (the consumer declares what it
  needs); Infrastructure fulfils it. Its files sit under four categories, each split by feature
  (`<Category>/<Feature>/`, namespace `PlanForge.Application.Contracts.<Category>.<Feature>`):
  - `Repositories/`: the `I*Repository` ports, database-backed `I*Store` ports such as
    `IDocumentChunkStore`, and the types a repository method returns.
  - `Services/`: every other outbound port Infrastructure implements, such as the file store,
    text extraction, job schedulers, progress feeds, `ICurrentUser`.
  - `Handlers/`: the six inbound ports that hosted services call (see Infrastructure below).
  - `Models/`: the records that cross the boundary: jobs, progress items, settings built from
    configuration, extraction records, and the commands of the inbound ports.
- **Application** depends on Contracts, Domain and the agents library's *contracts*
  (Abstractions) only. It orchestrates use cases, laid out by category, then feature:
  `Services/<Feature>/` holds the handlers with their validators and log classes,
  `Models/<Feature>/` the commands, queries, requests, responses and mappings that are not
  contracts, and `Helpers/<Feature>/` logic that is not a use case, such as the document chunker
  or a presenter. Each helper class is named for what it does, never `*Helper`.
- **Infrastructure** implements the Contracts ports and the agents library's ports
  (adapters), registers the LLM clients from the configured model profiles (one keyed `IChatClient`
  per agent that has an `Llm:Agents` entry, plus the unkeyed default for all others, or none
  when the LLM is not configured), probes each used profile once at startup, runs the
  document ingestion worker and the planning worker, and calls `AddPlanForgeAgents()`. The
  adapters for the agents library's ports live in `PlanForge.Infrastructure/Agents/` (MCP in
  `Agents/ExternalTools/`). It does **not** reference Application, so the compiler stops an
  adapter from calling a use case.
- **Hosted services reach use cases only through inbound ports.** The four hosted services in
  Infrastructure ([IngestionWorker](../src/App/PlanForge.Infrastructure/Documents/IngestionWorker.cs),
  [IngestionRecoveryService](../src/App/PlanForge.Infrastructure/Documents/IngestionRecoveryService.cs),
  [PlanningJobWorker](../src/App/PlanForge.Infrastructure/Planning/PlanningJobWorker.cs) and
  [PlanningRecoveryService](../src/App/PlanForge.Infrastructure/Planning/PlanningRecoveryService.cs))
  resolve one-method interfaces from Contracts `Handlers/`: for documents
  [IProcessRequirementsDocumentHandler](../src/App/PlanForge.Application.Contracts/Handlers/Documents/IProcessRequirementsDocumentHandler.cs),
  `IFailUnprocessedDocumentHandler` and `IRecoverInterruptedDocumentHandler`; for planning
  [IRunPlanningJobHandler](../src/App/PlanForge.Application.Contracts/Handlers/Planning/IRunPlanningJobHandler.cs),
  `IFailPlanningRunHandler` and `IRecoverInterruptedPlanningRunHandler`. Application's
  `AddApplication()` registers each handler under its interface. Every other handler stays a
  concrete class that only the Api calls; there is still no mediator (ADR 0005).
- **Application** calls the library only through Abstractions: on-demand facades
  (`ISkillAliasSuggester`, `ISkillHolderCounter`, `IAllocationReviewer`, `IRiskReviewer`, `ISwapSuggester`, `IBlueprintAdvisor`) inside the request, and the planning workflow
  through a queued job ([ADR 0023](adr/0023-application-calls-on-demand-library-facades.md)).
- **Api** maps HTTP to use cases. It never touches agents or the database directly. From the
  Domain it may use only the `PlanForge.Domain.Results` namespace (`Result`, `Result<T>`,
  `ResultError`, `ErrorType`), which the use cases return; it gets all data as Application DTOs
  ([ADR 0021](adr/0021-api-may-use-the-domain-result-types.md)).
- **Agents library**: Agents and Agents.Presentation use Microsoft Agent Framework and
  `Microsoft.Extensions.*` abstractions; Abstractions references only
  `Microsoft.Extensions.AI.Abstractions` (for `AIFunction`). The library gets its LLM
  (`IChatClient`) and host data (ports) from the host.

Why: [ADR 0001](adr/0001-clean-architecture.md), [ADR 0002](adr/0002-reusable-agents-library.md).

## How a host uses the agents library

```csharp
// Unkeyed default client, plus one keyed client per agent name (AgentNames.*), each built
// from the Llm:Default / Llm:Agents configuration (see "LLM endpoints" below).
services.AddChatClient(defaultChain);
services.AddKeyedChatClient(AgentNames.SolutionArchitect, architectChain);
// Host adapters are scoped: they use the owner-filtered DbContext and ICurrentUser (ADR 0012).
services.AddScoped<IResourcePoolSource, EfResourcePoolSource>();
services.AddScoped<ISkillAliasSource, EfSkillAliasSource>();
services.AddScoped<IRequirementsDocumentSource, EfRequirementsDocumentSource>();
services.AddScoped<IPlanningCheckpointStore, EfPlanningCheckpointStore>();
services.AddSingleton<IExternalToolSource, McpExternalToolSource>();       // optional MCP tools, only when ExternalTools:Servers is set (ADR 0015)
services.AddSingleton<ISkillNameNormaliser, DomainSkillNameNormaliser>();   // stateless (ADR 0013)
services.AddPlanForgeAgents();
services.AddPlanForgePresentation();                                        // optional
```

The library resolves the keyed client for each agent and uses the unkeyed one when there is no
keyed registration. It never knows which endpoint or model is behind a client. Each EF-backed
adapter is named `Ef<Port name without the I>`, so the port it implements is obvious.

## LLM endpoints

Every model is reached through an **OpenAI-compatible endpoint** named in configuration (for
example DeepSeek, Google Gemini, or a LiteLLM proxy in front of them). There is no
provider-specific code. An endpoint is only a connection: a base URL and an API key. A
**model profile** (`Llm:Models:<Profile>`, named after a role such as `Fast` or `Reasoning`)
names an endpoint, the `ModelId` that endpoint knows, and two capabilities: structured-output
mode and tool calling. Several profiles can share one endpoint. Each agent (or the default)
names a primary profile plus an ordered list of fallback profiles.

```mermaid
flowchart LR
    Agent["Agent in the library"] --> Keyed["Keyed IChatClient<br/>(OpenTelemetry, logging)"]
    Keyed --> Fallback["FallbackChatClient<br/>chain in configured order"]
    Fallback --> E1["Primary profile<br/>StructuredOutputChatClient<br/>SDK client with bounded retries"]
    Fallback -. "transient failure or<br/>missing tool calling" .-> E2["Fallback profile<br/>StructuredOutputChatClient<br/>SDK client with bounded retries"]
```

HTTP-level transient failures (timeouts, connection errors, 408, 429, 500, 502, 503, 504) are
retried by the SDK's retry policy; blank content in a successful response is retried by
`FallbackChatClient` on the same profile. Both are bounded by `MaxRetriesPerEndpoint`, then the
next profile is tried. 401, 403, other 4xx and caller cancellation fail at once.
Calls with tools skip profiles without tool calling, and startup fails if an agent that needs
tools has none in its chain. Logs and traces name the profile, endpoint and model that served
each call. Why: [ADR 0003](adr/0003-llm-access-through-ichatclient.md) (IChatClient only),
[ADR 0010](adr/0010-openai-compatible-endpoints-with-per-agent-models.md) (endpoints,
capabilities, fallback) and [ADR 0030](adr/0030-named-model-profiles-and-checked-in-llm-settings.md)
(model profiles, configuration shape).

**Everything except the key is checked in.** The `Llm` section of
[`appsettings.json`](../src/App/PlanForge.Api/appsettings.json) holds the endpoints (without
keys), the model profiles, `Llm:Default`, `Llm:Agents`, `Llm:Resilience` and
`Llm:StartupProbe`. Today it has one endpoint, `LiteLlm` (the LiteLLM proxy at
`http://127.0.0.1:4000/v1`), and two profiles on it: `Fast` (`planner-fast`) and `Reasoning`
(`planner-reasoning`). The default chain is Fast → Reasoning; `SolutionArchitect`,
`TaskDecomposer`, `ResourceMatcher` and `GapRiskReviewer` use Reasoning → Fast. `compose.yaml` overrides just the base URL for the API container
(`http://litellm:4000/v1`). The one secret is `Llm:Endpoints:LiteLlm:ApiKey`: user secrets on
the host, `.env.llm` in compose. The [provider spike](plans/day4-spikes.md#8-findings) measured
both profiles as `StructuredOutput: JsonObject` and `ToolCalling: true`.

| Situation | What happens |
|---|---|
| No endpoint has a key (a fresh clone, the test host, the first compose start) | The LLM is *not configured*: the app starts, logs one warning naming each key to set and the `dotnet user-secrets` command, registers no `IChatClient`, and the endpoint status reports `NotConfigured`. |
| Any time | Shape rules apply: a profile names a known endpoint, every route and fallback names a known profile, `Llm:Default` exists, `Llm:Agents` names known agents, base URLs are absolute http(s), `ModelId` is not blank, an agent that needs tools has a `ToolCalling: true` profile in its chain. A broken rule stops startup with the setting named. |
| At least one key set | Additionally, every endpoint used by a profile in some chain must have a key. |

From Day 2, a feature that needs a model treats "not configured" as an expected failure
(a `Result` mapped to ProblemDetails), never a crash or a fake answer.

**Startup probe.** Once per start, in the background, `LlmEndpointProbe`
(`PlanForge.Infrastructure/Ai/`) sends one tiny chat completion to each profile used by a chain
within `Llm:StartupProbe:Timeout` and caches the outcome, so a wrong URL, key or model alias all
show up. It never blocks or fails startup.
`GET /api/integrations/llm-endpoints` and the `/health` check only read that cache, so polling
them sends nothing to a provider. Why: [ADR 0017](adr/0017-opt-in-llm-configuration-outside-checked-in-settings.md)
(extends 0010). Details: [Day 1 plan](plans/day1-foundation.md).

The whole journey, step by step with every endpoint, is in [End-to-end flow](flow/end-to-end.md).

## Request flow: the Resource Pool

The Day 1 feature shows the path every CRUD request takes. Rules are written once, in the
Domain; the Api only translates.

```mermaid
sequenceDiagram
    participant Web as Angular store
    participant Api as ResourcePoolEndpoints (Api)
    participant H as AddTeamMemberHandler (Application)
    participant D as TeamMemberProfile, TeamMember (Domain)
    participant R as TeamMemberRepository (Infrastructure, EF Core)
    Web->>Api: POST /api/resource-pool/members
    Api->>H: HandleAsync(request)
    H->>D: TeamMemberProfile.Create(...) returns Result with every rule violation
    alt valid
        H->>D: TeamMember.Create(currentUser.Id, profile)
        H->>R: Add, SaveChangesAsync (owner query filter on every read)
        Api-->>Web: 201 TeamMemberResponse
    else invalid
        H-->>Api: Result failure (ResultError with Target, e.g. Skills[1].Name)
        Api-->>Web: 400 ValidationProblem, keys camel-cased by ToProblem() (skills[1].name)
    end
```

- `Result` and `ResultError` live in `PlanForge.Domain/Results/`, because domain factories return
  them and the Domain references nothing; Application returns the same types, and the Api reads
  them. The Api may use nothing else from the Domain: only this namespace
  ([ADR 0021](adr/0021-api-may-use-the-domain-result-types.md)).
- `ResultHttpMapping.ToProblem()` in the Api is the only place a `Result` becomes HTTP: it maps
  `ErrorType` to a status and `ResultError.Target` to a camelCase `errors` key in every path segment.
- Every member has an `OwnerId`, set from `ICurrentUser` (a single built-in user in v1). The
  `"Owner"` query filter in `PlanForgeDbContext` hides other owners' rows, so their IDs give
  `404`, never `403` ([ADR 0012](adr/0012-single-user-v1-with-ownership-seam.md)).
- The form's limits (default and maximum weekly hours, proficiency scale) come from
  `GET /api/resource-pool/member-rules`, read from configuration and Domain constants; the UI
  hard-codes none of them.
- At every start, `DatabaseInitializer` applies the EF Core migrations. When that start applied
  the first migration, it seeds a sample team once (Development only).

## Request flow: on-demand library facades

Day 2 (skill aliases) is the first feature that uses the agents library inside an HTTP request.
Short, on-demand work goes through a **facade** in Abstractions, called by a use case; only the
long planning workflow goes through a job queue
([ADR 0023](adr/0023-application-calls-on-demand-library-facades.md)).

```mermaid
sequenceDiagram
    participant Web as Angular store
    participant Api as SkillAliasEndpoints (Api)
    participant H as SuggestSkillAliasesHandler (Application)
    participant F as ISkillAliasSuggester (Abstractions facade)
    participant Lib as Skill Alias Suggester (PlanForge.Agents)
    Web->>Api: request suggestions
    Api->>H: HandleAsync
    H->>F: SuggestAsync(ungrouped pool skill names)
    F->>Lib: run with the keyed or default IChatClient, if registered
    Lib-->>H: AliasSuggestions (outcome enum + proposed groups)
    alt Completed
        H-->>Api: Result success (valid groups saved as Suggested)
        Api-->>Web: 200 suggestions
    else LlmNotConfigured, LlmUnavailable or InvalidModelResponse
        H-->>Api: Result failure, ErrorType.Unavailable
        Api-->>Web: 503 ProblemDetails, code SkillAliases.LlmNotConfigured, SkillAliases.LlmUnavailable or SkillAliases.InvalidModelResponse
    end
```

- Facades report expected failures as an **outcome enum**, never an exception; the use case maps
  each outcome to a `Result`. `ErrorType.Unavailable` becomes **503**, and `ToProblem()` adds the
  error code as a top-level `code` on every non-validation ProblemDetails, so the UI can tell
  "not configured" from "endpoint down" without parsing text. The suggester has three such
  outcomes, all `ErrorType.Unavailable` → 503: `LlmNotConfigured`, `LlmUnavailable`, and
  `InvalidModelResponse` (the model answered, but not in a usable form, even after a repair attempt), with codes
  `SkillAliases.LlmNotConfigured`, `SkillAliases.LlmUnavailable` and
  `SkillAliases.InvalidModelResponse` ([SkillAliasErrors](../src/App/PlanForge.Domain/SkillAliases/SkillAliasErrors.cs)).
- **Pool skill counts** are not stored. `GetPoolSkillsHandler` computes them on every read
  through `ISkillHolderCounter`, a synchronous facade over the library's deterministic
  `SkillMatcher`, so the Resource Pool screen and the planning workflow count holders with the
  same code. No LLM is involved.
- Changes to confirmed alias groups are serialised per owner so that two requests cannot create
  overlapping groups ([ADR 0024](adr/0024-serialise-confirmed-alias-group-changes-per-owner.md)).

## Database

PostgreSQL 18 runs in Docker on the developer's machine ([ADR 0019](adr/0019-postgresql-on-localhost-for-the-app-database.md),
a user decision that replaced SQLite):

```mermaid
flowchart LR
    Compose["compose.yaml<br/>postgres:18, 127.0.0.1:5432, named volume"] --> Server[("PostgreSQL")]
    Api["PlanForge.Api<br/>DatabaseInitializer: migrate, then seed once"] -- "database planforge" --> Server
    Tests["Infrastructure.Tests (database classes),<br/>Api.IntegrationTests"] -- "one planforge_test_* database<br/>per test class, dropped after" --> Server
```

- `docker compose up -d --wait` once, then `dotnet run` or `dotnet test`. The server listens on
  `127.0.0.1` only (NFR-6) with a dev-only user and password; other environments set
  `Persistence:ConnectionString` through user secrets or an environment variable.
- If the server is down, the API does not start, and every database test fails at once; both
  messages say how to start it. Domain, Application, Agents and architecture tests never need
  it.

## Document ingestion

A requirements document (pasted text, `.txt`, `.md`, `.markdown`, `.pdf`, `.docx` or `.pptx`,
up to 100 MB) is streamed to disk by the upload endpoint, which returns `202 Accepted`. A background worker in
Infrastructure, `IngestionWorker`, runs the Application use case `ProcessRequirementsDocument`
through its inbound port `IProcessRequirementsDocumentHandler` (Contracts `Handlers/Documents/`),
which detects the
type from the content, extracts text page by page or slide by slide, and splits it into chunks
with a source location, each step through a port that Infrastructure implements. Progress is
published over server-sent events. This is deterministic C# with no LLM call. Entities that are
queried directly carry an `OwnerId` and every query on them is filtered by the current user;
other entities are reached only through their owner-filtered aggregate. Why: [ADR 0011](adr/0011-large-document-ingestion-pipeline.md)
(superseded in part by [ADR 0014](adr/0014-deterministic-planning-workflow-with-csharp-allocation.md),
which makes `IRequirementsDocumentSource` paged), [ADR 0012](adr/0012-single-user-v1-with-ownership-seam.md).

- **Job state lives on the document row.** The document's `Status` and `ProcessingAttempts` are
  the only job state; there is no jobs table. The in-memory queue only wakes the worker
  ([ADR 0026](adr/0026-ingestion-job-state-on-the-document-row.md)).
- **Startup recovery.** Before requests are served, `IngestionRecoveryService` re-queues each
  unfinished document. A document that reaches `Ingestion:MaxProcessingAttempts` (3) is marked
  Failed instead. Orphan files are deleted.
- **One cross-owner query.** `IngestionRecoveryQueries` is the only place that skips the owner
  filter. It reads document IDs and owners only; an architecture test fails if any other file
  does so ([ADR 0026](adr/0026-ingestion-job-state-on-the-document-row.md)).
- **Ingestion formats.** `.txt`, `.md`, `.markdown`, pasted text, `.pdf` (PdfPig), `.docx` and
  `.pptx` (DocumentFormat.OpenXml) are accepted. Only Infrastructure references those packages.
  Other types are stored as Failed with an unsupported-type error. Plans: [projects ingestion](plans/projects-ingestion.md)
  and [PDF, Word and PowerPoint extraction](plans/pdf-office-extraction.md).

## Agent workflow

```mermaid
sequenceDiagram
    actor User
    participant Web as Angular
    participant Api
    participant Worker as Ingestion worker (Infrastructure)
    participant Planner as Planning worker (Infrastructure)
    participant Wf as Planning workflow (agents library)
    participant LLM as IChatClient per agent
    User->>Web: Paste text or upload document(s)
    Web->>Api: POST document (streamed body)
    Note over Api: Upload use case: stream to the file store<br/>(size limit), then enqueue the ingestion job
    Api-)Worker: Ingestion job (queued)
    Api-->>Web: 202 Accepted (document ID)
    Worker-->>Web: Progress events via Api SSE (checking, extracting, chunking, ready)
    User->>Web: Start plan
    Web->>Api: POST planning-runs
    Note over Api: StartPlanningRun: resolve the scope,<br/>create the run, enqueue the planning job
    Api-)Planner: Planning job (queued)
    Api-->>Web: 202 Accepted (run ID)
    Planner->>Wf: StartAsync (owner scope)
    Wf-->>Planner: PlanningUpdate stream
    Planner-->>Web: Progress events via Api SSE (stages, chunks done / total, step warnings) agent-text events (draft text of a step, never stored) and external-call events (which external tool an agent called, never stored)
    loop Each chunk of each ready document
        Wf->>LLM: Chunk as delimited data, no tools
        LLM-->>Wf: Evidence with quotes
    end
    Note over Wf: C# reduce: merge, de-duplicate,<br/>drop quotes not found verbatim
    Wf->>LLM: Solution Architect: digest + pool skills (tools, optional MCP)
    Note over Wf: Checkpoint 1: RequestPort, checkpoint saved<br/>through IPlanningCheckpointStore, run object ends
    Wf-->>Planner: Tech blueprint awaiting review
    Planner-->>Web: Blueprint, via Api SSE (run status: awaiting review)
    User->>Web: Override / approve
    Web->>Api: POST blueprint-decision
    Note over Api: DecideBlueprint: validate,<br/>enqueue a resume job
    Api-)Planner: Resume job (queued)
    Api-->>Web: 202 Accepted
    Planner->>Wf: Resume from checkpoint with the decision
    Wf->>LLM: Task Decomposer: epics, stories, tasks (tools)
    Note over Wf: C# checks the tree, then the allocator assigns every hour<br/>and derives each story owner
    Wf-->>Planner: PlanProposal (workflow ends)
    Note over Planner: Saved as plan version 1 = checkpoint 2 (app state)
    User->>Web: Filter the plan tree and charts, edit an estimate
    User->>Web: Ask for explanations (on-demand Resource Matcher review, outside the workflow)
    User->>Web: What-if chat (parse, check preview, apply as the next version; C# checks every change, ADR 0044)
    User->>Web: Export deck (Executive or Technical): C# plans the slides, the LLM only words the narrative, a fixed text is the fallback (ADR 0051)
```

- **Code-driven workflow.** The run is a fixed Microsoft Agent Framework graph. A C# verifier
  follows every agent; the Requirements Analyst maps over chunks with fan-out and fan-in.
  Checkpoint 1 pauses the workflow; checkpoint 2 is a saved plan version. The topology is at
  version 5 (`PlanningTopology.Version`): the intake scope check ([ADR 0053](adr/0053-intake-scope-check-as-first-workflow-stage.md))
  runs first and can end the run with `NeedsClarification` when the documents are not buildable, describe different products or contradict each other ([ADR 0066](adr/0066-intake-check-judges-one-product-and-cross-document-conflicts.md); the reason is stored on the run). A run paused under an older topology (4 or below) must be started again.
- **C# assigns, the LLM explains.** A deterministic allocator assigns each task in full or
  leaves it unassigned, closest proficiency fit first, then specialists
  ([ADR 0057](adr/0057-closest-fit-proficiency-in-the-allocator.md)). An estimate edit recomputes the allocation in
  Application through the pure `IPlanAllocator`, with no model call, and saves a new plan version.
  An accepted Resource Matcher suggestion changes the plan only when the user applies it
  (see [Resource Matcher review](#resource-matcher-review-on-demand-per-plan-version)).
- **External tools through a port.** The host connects to MCP servers (Microsoft Learn and AWS Knowledge,
  HTTP only) and passes `AIFunction`s through `IExternalToolSource`. Only the Solution Architect
  and the Gap & Risk Reviewer get them; results are untrusted and never set a number. A failing
  server does not stop the run: the step emits one `PlanningWarningEvent`, streamed as
  `StepWarning` ([plan §3.2](plans/agentic-architecture.md#32-records-public-contracts-and-internal-messages)).
- **Retry a failed run.** A failed run waits for the user. `POST
  /api/projects/{projectId}/planning-runs/{runId}/retry` → `RetryPlanningRun` (Application)
  queues a retry job → `PlanningJobWorker` passes it to `IRunPlanningJobHandler`, whose handler in
  Application calls `IPlanningWorkflow.RetryFailedRunAsync`, which
  restores the latest checkpoint and re-runs only the failed step (for chunks, only the failed
  ones). A process restart resumes a running run but never retries a failed one. Details:
  [plan §4.5](plans/agentic-architecture.md#45-failure-and-retry) and
  [§3.3](plans/agentic-architecture.md#33-endpoints).

The Api never calls agents: it queues planning jobs, and the planning worker starts and resumes
the workflow through the `IRunPlanningJobHandler` inbound port (short on-demand calls go through facades, see above). **C# decides anything that must be correct**: hours, capacity, skill matching,
tags, pool counts, risks, and the assignments themselves. The LLM proposes, explains and
suggests, and C# checks every proposal before it is kept; some checks are also offered to
agents as tools. See `.claude/rules/agents-workflow.md`. Details: the
[agentic architecture plan](plans/agentic-architecture.md),
[ADR 0014](adr/0014-deterministic-planning-workflow-with-csharp-allocation.md) and
[ADR 0015](adr/0015-external-mcp-tools-through-a-host-port.md). A knowledge base of reference
projects is planned for the next release ([ADR 0016](adr/0016-knowledge-base-of-reference-projects.md), Proposed).

### Plan hierarchy

A plan is a tree: **epic → story → task**
([ADR 0040](adr/0040-plan-hierarchy-checked-in-csharp-with-derived-owners-and-rollups.md),
[plan](plans/plan-hierarchy.md)). It is stored as flat lists (`Epics`, `Stories`, and tasks with a
`StoryId`) in the plan version's JSON `content` column, so there is no migration. There are
exactly three levels, and a parent is a typed id one level up, so the tree cannot contain a cycle.

- **The LLM proposes, C# checks.** The Task Decomposer answers with a nested tree.
  [PlanHierarchyValidator](../src/Agents/PlanForge.Agents/Tasks/PlanHierarchyValidator.cs) rejects
  duplicate keys, a task in two stories, orphans, empty stories and epics, and over-limit plans.
  [PlanHierarchyVerifier](../src/Agents/PlanForge.Agents/Tasks/PlanHierarchyVerifier.cs) runs it
  after the agent, with the existing one-round repair and the `TasksInvalid` failure path
  (Retry). The agent can run the same check as the tool
  [ValidatePlanHierarchyTool](../src/Agents/PlanForge.Agents/Tools/ValidatePlanHierarchyTool.cs).
  C# numbers the ids (`E1`, `S1.1`, `T1`).
- **Story owners are derived after allocation.**
  [StoryOwnerSelector](../src/Agents/PlanForge.Agents/Allocation/StoryOwnerSelector.cs), called by
  [PlanAllocator](../src/Agents/PlanForge.Agents/Allocation/PlanAllocator.cs), picks the person
  with the most hours in the story, then the most tasks, then the lowest member id. Owning costs no
  hours. The owners are part of `AllocationResult`, so every reallocation recomputes them.
- **Roll-ups are computed on read, never stored.**
  [PlanRollupCalculator](../src/App/PlanForge.Application/Helpers/Plans/PlanRollupCalculator.cs)
  derives hours, task, unassigned and skill-gap counts and people for each story and epic. A task is
  `Assigned`, `Unassigned` or `SkillGap`.

### Plan views: filters and charts

The two plan-version reads and `POST estimate-changes` accept the optional query parameters `q`,
`assignee`, `layer` and `status`
([PlanFilterRequest](../src/App/PlanForge.Application/Models/Plans/PlanFilterRequest.cs)). One call
returns the tree (matches keep their ancestors as context rows), the roll-ups and the chart series
for the matching tasks. Application computes everything: the filter dropdown values in
[PlanFilterOptionsBuilder](../src/App/PlanForge.Application/Helpers/Plans/PlanFilterOptionsBuilder.cs)
and the four chart series in
[PlanChartsBuilder](../src/App/PlanForge.Application/Helpers/Plans/PlanChartsBuilder.cs). Summary
totals always cover the whole plan. The browser only expands and collapses nodes and draws the
charts (SVG, no chart package); it sums nothing.

### Resource Matcher review (on demand, per plan version)

Built (Day 5b). [ADR 0039](adr/0039-resource-matcher-reviews-each-plan-version-on-demand.md)
decides it; plan: [day5b-matcher-suggestions.md](plans/day5b-matcher-suggestions.md). The Resource
Matcher runs **on demand for one plan version, outside the planning workflow**. It adds no workflow
step, so the topology stayed at 4 then. This replaces the earlier placement after the allocator in the
[agentic architecture plan](plans/agentic-architecture.md) (§4.1, §4.4).

- **Facade.** [IAllocationReviewer](../src/Agents/PlanForge.Agents.Abstractions/Allocation/IAllocationReviewer.cs)
  in Abstractions is called by `ReviewPlanVersionHandler` inside the request
  ([ADR 0023](adr/0023-application-calls-on-demand-library-facades.md)). The implementation is
  [AllocationReviewer](../src/Agents/PlanForge.Agents/Allocation/AllocationReviewer.cs).
- **The LLM proposes.** The matcher step
  ([ResourceMatcherStep](../src/Agents/PlanForge.Agents/Agents/ResourceMatcher/ResourceMatcherStep.cs),
  prompt [ResourceMatcher.md](../src/Agents/PlanForge.Agents/Prompts/ResourceMatcher.md)) writes an
  explanation for allocation decisions and proposes pin suggestions (move a task to a person).
- **C# checks.** The agent can call
  [CheckAllocationAdjustmentTool](../src/Agents/PlanForge.Agents/Tools/CheckAllocationAdjustmentTool.cs),
  which uses [AllocationSuggestionChecker](../src/Agents/PlanForge.Agents/Allocation/AllocationSuggestionChecker.cs)
  to re-run the deterministic allocator with the pin added. Then
  [AllocationCommentaryVerifier](../src/Agents/PlanForge.Agents/Allocation/AllocationCommentaryVerifier.cs)
  rejects explanations that name made-up ids or numbers. Finally `AllocationReviewer` accepts or
  rejects each suggestion with a
  [RejectionReason](../src/Agents/PlanForge.Agents.Abstractions/Allocation/RejectionReason.cs)
  (for example `UnknownTask`, `MemberNotQualified`, `ExceedsAvailableHours`,
  `WouldUnassignOtherTask`, `ConflictsWithUserPin`, `NoChange`). The LLM proposes, C# decides
  ([ADR 0014](adr/0014-deterministic-planning-workflow-with-csharp-allocation.md)).
- **Storage.** The app stores the commentary once per plan version
  (`POST /api/.../plan-versions/{versionId}/commentary`; a read returns
  `Plans.CommentaryNotAvailable` until it exists). Nothing changes the plan by itself: applying a
  suggestion (`.../suggestions/{suggestionId}/apply`) or pinning a task (`.../pin-changes`) writes
  a **new plan version** through
  [NextPlanVersionWriter](../src/App/PlanForge.Application/Helpers/Plans/NextPlanVersionWriter.cs),
  which reallocates with the pin through `IPlanAllocator`.
- **Failures never block the plan.** The review returns 503 ProblemDetails with the code
  `Plans.CommentaryLlmNotConfigured` (no LLM configured), `Plans.CommentaryLlmUnavailable` (the
  model did not respond) or `Plans.CommentaryInvalid` (its output was unusable), defined in
  [PlanVersionErrors](../src/App/PlanForge.Domain/Planning/PlanVersionErrors.cs). The UI shows an
  "unavailable" state.

### Gaps and risks (found on read, explained by the reviewer)

Built (Day 6). [ADR 0042](adr/0042-gap-risk-findings-on-read-and-reviewer-facade.md) decides it;
plan: [day6-gap-risk-review.md](plans/day6-gap-risk-review.md). The workflow topology stayed at 4 then.

- **C# finds.** [PlanRiskAnalyzer](../src/Agents/PlanForge.Agents/Risk/PlanRiskAnalyzer.cs) behind
  `IPlanRiskAnalyzer` is pure and model-free. From a version's allocation it finds four kinds:
  unassignable tasks (with the members who could be upskilled), people at or above the overload
  threshold, skills with a single qualified holder (bus factor) and bottleneck tasks. The app runs
  it **on every read** through
  [PlanRiskFinder](../src/App/PlanForge.Application/Helpers/Plans/PlanRiskFinder.cs), so an estimate
  edit gives the new version fresh findings without a new run. The thresholds (Planning policy:
  `OverloadThresholdPercent`, `BottleneckMinimumDependants`) are frozen on each version in
  `PlanContent.RiskPolicy`.
- **The LLM explains.** [IRiskReviewer](../src/Agents/PlanForge.Agents.Abstractions/Risk/IRiskReviewer.cs)
  (facade, outcome enum) runs the
  [GapRiskReviewerStep](../src/Agents/PlanForge.Agents/Agents/GapRiskReviewer/GapRiskReviewerStep.cs):
  a sentence per finding and, for an unassignable task, Hire or Upskill. C# supplies the upskill
  candidates, and
  [RiskReviewVerifier](../src/Agents/PlanForge.Agents/Risk/RiskReviewVerifier.cs) drops anything it
  cannot verify; no valid recommendation means none is shown. A version with no findings makes no
  model call.
- **Storage.** The review is written once per version (`PlanVersions.RiskReview`, first write
  wins). It runs as the `ReviewingRisks` stage of each planning run and on demand through
  `POST /api/.../plan-versions/{versionId}/risk-review`. Failures never block the plan: the run
  saves version 1 without a review, and the endpoint returns 503 with
  `Plans.RiskReviewLlmNotConfigured`, `Plans.RiskReviewLlmUnavailable` or `Plans.RiskReviewInvalid`.

### Run status

A planning run's status moves through the states below. `Running` also carries a stage
(`CheckingScope`, `Analysing`, `DesigningBlueprint`, `ApplyingDecision`). A failed run waits for the user, who
retries it. `NeedsClarification` is terminal and not an error: the user revises the documents and starts a new run.

```mermaid
stateDiagram-v2
    [*] --> Running
    Running --> NeedsClarification: documents describe nothing to build (ADR 0053)
    Running --> AwaitingBlueprintReview: blueprint ready (checkpoint 1)
    AwaitingBlueprintReview --> Running: decision saved (stage ApplyingDecision)
    Running --> BlueprintApproved: decision applied
    Running --> Failed: step failed
    Failed --> Running: user retries from the latest checkpoint
```

## Tracing a planning run

One planning run is one trace, so a demo can show where the time and the tokens went. The trace ID comes from the run's ID
(`PlanningTraceContext`), so the resume after the blueprint review lands in the same trace; the workflow executors take the parent
context explicitly because the Agent Framework does not flow `Activity.Current` across a resume ([ADR 0048](adr/0048-traces-export-over-otlp-to-a-standalone-aspire-dashboard.md)).

```
planning job (PlanForge.Jobs)
  stage span (analyse, design blueprint, decompose, allocate, ...)   PlanForge.Agents
    agent step span (carries the agent name)
      LLM call span "chat {model}" (agent, model, duration, tokens, chain)  PlanForge.Llm
      external tool call span
document ingestion (job span PlanForge.Jobs; stage spans PlanForge.Ingestion): checking, extracting, chunking, with page and chunk counts
```

- Only the API exports spans and logs (OpenTelemetry packages, OTLP/gRPC). The libraries only create `ActivitySource`s, so they stay independent of the host.
- Leave `Telemetry:OtlpEndpoint` empty and nothing is exported; a dashboard that is down never stops a run.
- The `planforge.llm.chain` tag on an LLM call span is the model chain's name (the agent's name when it has its own `Llm:Agents` route, otherwise `Default`). Every LLM call span also carries `gen_ai.agent.name`, so on-demand calls (what-if, resource matcher review, skill aliases, deck narrative) show their agent too. They run outside a planning trace, so they appear as root spans ([ADR 0052](adr/0052-information-logs-export-over-otlp-and-agent-tagged-llm-spans.md); the exporter samples every `PlanForge.*` span).
- Logs: `PlanForge` and `Microsoft.Hosting.Lifetime` export at Information, all other categories at Warning, each with the trace ID so the dashboard links a log to its span. Exported exceptions keep type and stack trace, not the message. Log levels come from code and are re-applied when configuration reloads, so a `Logging:OpenTelemetry:LogLevel` setting is ignored.
- Spans and logs carry counts, names, models and durations. They never carry document text, prompts, keys or full model answers; `SampleScenarioTests` checks the spans and `ExportedLogTests` checks the logs.

## Cross-cutting decisions

| Concern | Decision | ADR |
|---|---|---|
| LLM access | `Microsoft.Extensions.AI.IChatClient` only | [0003](adr/0003-llm-access-through-ichatclient.md) |
| LLM endpoints | OpenAI-compatible endpoints; capabilities and fallbacks per agent by configuration | [0010](adr/0010-openai-compatible-endpoints-with-per-agent-models.md) (superseded in part by [0030](adr/0030-named-model-profiles-and-checked-in-llm-settings.md)) |
| LLM configuration | Named model profiles over shared endpoints; everything checked in except the API key; no key means "not configured", a valid state | [0030](adr/0030-named-model-profiles-and-checked-in-llm-settings.md), [0017](adr/0017-opt-in-llm-configuration-outside-checked-in-settings.md) (superseded in part) |
| Document ingestion | Streamed upload, background extraction and chunking, map-reduce analysis with verified quotes | [0011](adr/0011-large-document-ingestion-pipeline.md) (superseded in part by [0014](adr/0014-deterministic-planning-workflow-with-csharp-allocation.md) and [0019](adr/0019-postgresql-on-localhost-for-the-app-database.md)) |
| Database | PostgreSQL on localhost via Docker Compose; EF Core migrations at startup; one database per test class on the same local server, no Testcontainers | [0019](adr/0019-postgresql-on-localhost-for-the-app-database.md) |
| Ownership | Single user in v1; owner on every record, global owner query filter | [0012](adr/0012-single-user-v1-with-ownership-seam.md) |
| Skill matching | Free-text skills, deterministic matching through user-confirmed alias groups | [0013](adr/0013-confirmed-skill-aliases-for-matching.md) |
| Planning workflow | Fixed MAF workflow (topology 5); C# allocator assigns; checkpoint 2 is app state | [0014](adr/0014-deterministic-planning-workflow-with-csharp-allocation.md) |
| Plan hierarchy | Epic → story → task in the plan JSON; the LLM proposes, C# validates, derives story owners and computes roll-ups, filters and chart series | [0040](adr/0040-plan-hierarchy-checked-in-csharp-with-derived-owners-and-rollups.md) |
| Resource Matcher | On-demand review per plan version behind `IAllocationReviewer`, outside the workflow; C# verifies every explanation and suggestion | [0039](adr/0039-resource-matcher-reviews-each-plan-version-on-demand.md) |
| Gaps and risks | Findings computed on read by a pure analyzer; the Gap & Risk Reviewer explains them behind `IRiskReviewer`, stored once per version | [0042](adr/0042-gap-risk-findings-on-read-and-reviewer-facade.md) |
| Swap suggestions | On-demand Swap Suggester behind `ISwapSuggester`; the browser holds the conversation, C# cleans the answer and enforces the limits | [0054](adr/0054-swap-suggestions-from-an-on-demand-agent-with-a-client-held-conversation.md) |
| Blueprint discussion | On-demand Blueprint Advisor behind `IBlueprintAdvisor`; the browser holds the conversation, accepted changes become ordinary pending swaps | [0055](adr/0055-blueprint-discussion-through-an-advisor-agent-whose-changes-become-swaps.md) |
| Architecture diagram | The architect proposes people, external systems and arrows; C# keeps only what it can verify; the browser draws a hand-built SVG diagram with right-angled routed arrows and joins origin and gap live | [0067](adr/0067-hand-built-c4-container-diagram-with-banded-layout.md) |
| External call budget | The Solution Architect's call budget grows with the expected choices up to a ceiling; citation limits come from configuration | [0068](adr/0068-scaled-external-call-budget-and-configured-citation-limits.md) |
| External tools | MCP owned by the host, supplied through `IExternalToolSource`; Microsoft Learn and AWS Knowledge (AWS for the Solution Architect only), HTTP only; calls stream live and a usage summary is stored with results | [0015](adr/0015-external-mcp-tools-through-a-host-port.md), [0047](adr/0047-external-tool-calls-stream-live-and-usage-is-stored-with-results.md) |
| Application boundary | Ports and boundary records in `PlanForge.Application.Contracts`; Infrastructure never references Application; hosted services call six inbound `Handlers/` ports; both projects laid out by category, then feature | [0038](adr/0038-application-contracts-project-and-category-feature-layout.md) |
| HTTP API | Minimal APIs, one explicit endpoint group per feature; no mediator library | [0005](adr/0005-minimal-apis-and-explicit-use-cases.md) |
| On-demand library calls | Use cases call Abstractions facades inside the request; facades return an outcome enum, mapped to a `Result` | [0023](adr/0023-application-calls-on-demand-library-facades.md) |
| Errors | `Result` (in the Domain) for expected failures → RFC 7807 ProblemDetails via `ToProblem()` (`Unavailable` → 503, top-level `code`); the Api may use only the Domain's `Results` namespace | [0005](adr/0005-minimal-apis-and-explicit-use-cases.md), [0021](adr/0021-api-may-use-the-domain-result-types.md), [0023](adr/0023-application-calls-on-demand-library-facades.md) |
| Testing | xUnit v3 on Microsoft Testing Platform, Shouldly, NSubstitute; Vitest | [0004](adr/0004-testing-stack.md) |
| Build quality | Warnings as errors, analyzers, central package versions | [0006](adr/0006-strict-build-and-sdk.md) |
