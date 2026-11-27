# Architecture

ReqMapper is a **Clean Architecture** ASP.NET Core application plus a **separately packaged
agents library**. The agents library knows nothing about this application, so it can be reused
in any .NET host by registering it in the service container.

## Projects and dependencies

```mermaid
flowchart LR
    subgraph App["ReqMapper application (src/App)"]
        Api["ReqMapper.Api<br/>minimal API endpoints<br/>composition root"]
        Application["ReqMapper.Application<br/>use cases, DTOs, ports"]
        Domain["ReqMapper.Domain<br/>entities, rules"]
        Infrastructure["ReqMapper.Infrastructure<br/>EF Core + SQLite, ingestion and planning workers,<br/>IChatClient per agent, agent port adapters"]
    end
    subgraph Lib["Reusable agents library (src/Agents), NuGet packages"]
        Abstractions["ReqMapper.Agents.Abstractions<br/>contracts + ports"]
        Agents["ReqMapper.Agents<br/>MAF agents, tools, workflow"]
        Presentation["ReqMapper.Agents.Presentation<br/>optional .pptx add-on"]
    end
    Web["src/web<br/>Angular"] -- "HTTP /api" --> Api
    Api --> Application
    Api --> Infrastructure
    Application --> Domain
    Application --> Abstractions
    Infrastructure --> Application
    Infrastructure --> Agents
    Infrastructure --> Presentation
    Agents --> Abstractions
    Presentation --> Abstractions
```

Arrows point from a project to what it depends on. The rules (enforced by
`tests/ReqMapper.ArchitectureTests`):

- **Domain** depends on nothing. Business rules live here.
- **Application** depends on Domain and on the agents library's *contracts* only. It declares
  the ports it needs (e.g. repositories) and orchestrates use cases.
- **Infrastructure** implements Application's ports and the agents library's ports
  (adapters), registers the LLM clients from the configured endpoints (one keyed `IChatClient`
  per agent that has an `Llm:Agents` entry, plus the unkeyed default for all others), runs the
  document ingestion worker and the planning worker, and calls `AddReqMapperAgents()`. The
  adapters for the agents library's ports live in `ReqMapper.Infrastructure/Agents/` (MCP in
  `Agents/ExternalTools/`).
- **Api** maps HTTP to use cases. It never touches agents or the database directly.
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
services.AddScoped<IExternalToolSource, McpExternalToolSource>();          // optional MCP tools (ADR 0015)
services.AddSingleton<ISkillNameNormaliser, DomainSkillNameNormaliser>();   // stateless (ADR 0013)
services.AddReqMapperAgents();
services.AddReqMapperPresentation();                                        // optional
```

The library resolves the keyed client for each agent and uses the unkeyed one when there is no
keyed registration. It never knows which endpoint or model is behind a client. Each EF-backed
adapter is named `Ef<Port name without the I>`, so the port it implements is obvious.

## LLM endpoints

Every model is reached through an **OpenAI-compatible endpoint** named in configuration (for
example DeepSeek, Google Gemini, or a LiteLLM proxy in front of them). There is no
provider-specific code. Each endpoint has a base URL, an API key (always required), a default
model and two capabilities: structured-output mode and tool calling. Each agent (or the
default) names a primary endpoint and model plus an ordered list of fallbacks.

```mermaid
flowchart LR
    Agent["Agent in the library"] --> Keyed["Keyed IChatClient<br/>(OpenTelemetry, logging)"]
    Keyed --> Fallback["FallbackChatClient<br/>chain in configured order"]
    Fallback --> E1["Primary endpoint<br/>StructuredOutputChatClient<br/>SDK client with bounded retries"]
    Fallback -. "transient failure or<br/>missing tool calling" .-> E2["Fallback endpoint<br/>StructuredOutputChatClient<br/>SDK client with bounded retries"]
```

HTTP-level transient failures (timeouts, connection errors, 408, 429, 500, 502, 503, 504) are
retried by the SDK's retry policy; blank content in a successful response is retried by
`FallbackChatClient` on the same endpoint. Both are bounded by `MaxRetriesPerEndpoint`, then the
next endpoint is tried. 401, 403, other 4xx and caller cancellation fail at once.
Calls with tools skip endpoints without tool calling, and startup fails if an agent that needs
tools has none in its chain. Logs and traces name the endpoint and model that served each call.
Why: [ADR 0003](adr/0003-llm-access-through-ichatclient.md) (IChatClient only), superseded in
part by [ADR 0010](adr/0010-openai-compatible-endpoints-with-per-agent-models.md) (endpoints,
models per agent, fallback).

## Document ingestion

A requirements document (pasted text, `.txt`, `.md`, `.pdf`, `.docx` or `.pptx`, up to 100 MB)
is streamed to disk by the upload endpoint, which returns `202 Accepted`. A background worker in
Infrastructure runs the Application use case `ProcessRequirementsDocument`, which detects the
type from the content, extracts text page by page or slide by slide, and splits it into chunks
with a source location, each step through a port that Infrastructure implements. Progress is
published over server-sent events. This is deterministic C# with no LLM call. Entities that are
queried directly carry an `OwnerId` and every query on them is filtered by the current user;
other entities are reached only through their owner-filtered aggregate. Why: [ADR 0011](adr/0011-large-document-ingestion-pipeline.md)
(superseded in part by [ADR 0014](adr/0014-deterministic-planning-workflow-with-csharp-allocation.md),
which makes `IRequirementsDocumentSource` paged), [ADR 0012](adr/0012-single-user-v1-with-ownership-seam.md).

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
    Note over Api: StartPlanningRun: create the run,<br/>enqueue the planning job
    Api-)Planner: Planning job (queued)
    Api-->>Web: 202 Accepted (run ID)
    Planner->>Wf: StartAsync (owner scope)
    Wf-->>Planner: PlanningUpdate stream
    Planner-->>Web: Progress events via Api SSE (stages, chunks done / total, step warnings)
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
    Wf->>LLM: Task Decomposer (tools)
    Note over Wf: C# allocator assigns every hour
    Wf->>LLM: Resource Matcher explains, suggests pins
    Note over Wf: C# re-checks each suggestion, finds risks
    Wf->>LLM: Gap & Risk Reviewer (optional MCP)
    Wf-->>Planner: PlanProposal (workflow ends)
    Note over Planner: Saved as plan version 1 = checkpoint 2 (app state)
    User->>Web: What-If chat, apply suggestions, finalise
    Web->>Api: Export deck (optional)
```

- **Code-driven workflow.** The run is a fixed Microsoft Agent Framework graph. A C# verifier
  follows every agent; the Requirements Analyst maps over chunks with fan-out and fan-in.
  Checkpoint 1 pauses the workflow; checkpoint 2 is a saved plan version, and What-If changes
  run a short replan workflow (numbers first, then explanations and review stream in).
- **C# assigns, the LLM explains.** A deterministic allocator assigns each task in full or
  leaves it unassigned, specialists first. The Resource Matcher only explains and suggests; an
  accepted suggestion changes the plan only when the user applies it.
- **External tools through a port.** The host connects to MCP servers (v1: Microsoft Learn,
  HTTP only) and passes `AIFunction`s through `IExternalToolSource`. Only the Solution Architect
  and the Gap & Risk Reviewer get them; results are untrusted and never set a number. A failing
  server does not stop the run: the step emits one `PlanningWarningEvent`, streamed as
  `StepWarning` ([plan §3.2](plans/agentic-architecture.md#32-records-public-contracts-and-internal-messages)).
- **Retry a failed run.** A failed run waits for the user. `POST
  /api/projects/{projectId}/planning-runs/{runId}/retry` → `RetryPlanningRun` (Application)
  queues a retry job → `PlanningJobWorker` calls `IPlanningWorkflow.RetryFailedRunAsync`, which
  restores the latest checkpoint and re-runs only the failed step (for chunks, only the failed
  ones). A process restart resumes a running run but never retries a failed one. Details:
  [plan §4.5](plans/agentic-architecture.md#45-failure-and-retry) and
  [§3.3](plans/agentic-architecture.md#33-endpoints).

The Api never calls agents: it queues planning jobs, and the planning worker starts and resumes
the workflow. **C# decides anything that must be correct**: hours, capacity, skill matching,
tags, pool counts, risks, and the assignments themselves. The LLM proposes, explains and
suggests, and C# checks every proposal before it is kept; some checks are also offered to
agents as tools. See `.claude/rules/agent-framework.md`. Details: the
[agentic architecture plan](plans/agentic-architecture.md),
[ADR 0014](adr/0014-deterministic-planning-workflow-with-csharp-allocation.md) and
[ADR 0015](adr/0015-external-mcp-tools-through-a-host-port.md). A knowledge base of reference
projects is planned for the next release ([ADR 0016](adr/0016-knowledge-base-of-reference-projects.md), Proposed).

## Cross-cutting decisions

| Concern | Decision | ADR |
|---|---|---|
| LLM access | `Microsoft.Extensions.AI.IChatClient` only | [0003](adr/0003-llm-access-through-ichatclient.md) |
| LLM endpoints | OpenAI-compatible endpoints; endpoint, model, capabilities and fallbacks per agent by configuration | [0010](adr/0010-openai-compatible-endpoints-with-per-agent-models.md) |
| Document ingestion | Streamed upload, background extraction and chunking, map-reduce analysis with verified quotes | [0011](adr/0011-large-document-ingestion-pipeline.md) (superseded in part by [0014](adr/0014-deterministic-planning-workflow-with-csharp-allocation.md)) |
| Ownership | Single user in v1; owner on every record, global owner query filter | [0012](adr/0012-single-user-v1-with-ownership-seam.md) |
| Skill matching | Free-text skills, deterministic matching through user-confirmed alias groups | [0013](adr/0013-confirmed-skill-aliases-for-matching.md) |
| Planning workflow | Fixed MAF workflow; C# allocator assigns, Resource Matcher explains; checkpoint 2 is app state | [0014](adr/0014-deterministic-planning-workflow-with-csharp-allocation.md) |
| External tools | MCP owned by the host, supplied through `IExternalToolSource`; Microsoft Learn, HTTP only, two agents | [0015](adr/0015-external-mcp-tools-through-a-host-port.md) |
| HTTP API | Minimal APIs, one explicit endpoint group per feature; no mediator library | [0005](adr/0005-minimal-apis-and-explicit-use-cases.md) |
| Errors | `Result` for expected failures → RFC 7807 ProblemDetails | [0005](adr/0005-minimal-apis-and-explicit-use-cases.md) |
| Testing | xUnit v3 on Microsoft Testing Platform, Shouldly, NSubstitute; Vitest | [0004](adr/0004-testing-stack.md) |
| Build quality | Warnings as errors, analyzers, central package versions | [0006](adr/0006-strict-build-and-sdk.md) |
