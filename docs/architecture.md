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
        Infrastructure["ReqMapper.Infrastructure<br/>EF Core + SQLite, IChatClient,<br/>agent port adapters"]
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
  (adapters), registers the LLM provider, and calls `AddReqMapperAgents()`.
- **Api** maps HTTP to use cases. It never touches agents or the database directly.
- **Agents library** depends only on Microsoft Agent Framework and `Microsoft.Extensions.*`
  abstractions. It gets its LLM (`IChatClient`) and host data (ports) from the host.

Why: [ADR 0001](adr/0001-clean-architecture.md), [ADR 0002](adr/0002-reusable-agents-library.md).

## How a host uses the agents library

```csharp
services.AddChatClient(/* GitHub Models, Ollama or Azure AI Foundry */);
services.AddSingleton<IResourcePoolSource, SqliteResourcePoolSource>();   // host adapter
services.AddSingleton<ICheckpointStore, SqliteCheckpointStore>();         // host adapter
services.AddReqMapperAgents();
services.AddReqMapperPresentation();                                      // optional
```

## Agent workflow

```mermaid
sequenceDiagram
    actor User
    participant Web as Angular
    participant Api
    participant Wf as Planning workflow (agents library)
    participant LLM as IChatClient
    User->>Web: Paste requirements document
    Web->>Api: Start plan
    Api->>Wf: Run Solution Architect
    Wf->>LLM: Prompt + pool skills (tools)
    Wf-->>Api: Tech blueprint, paused at checkpoint 1
    Api-->>Web: Blueprint (live progress via streaming)
    User->>Web: Override / approve
    Web->>Api: Approve blueprint
    Api->>Wf: Resume: Decomposer → Matcher → Gap Reviewer
    Note over Wf: Deterministic C# tools check capacity<br/>and skills at every step
    Wf-->>Api: Allocation plan, paused at checkpoint 2
    User->>Web: What-If chat, finalise
    Web->>Api: Export deck (optional)
```

Correctness-critical logic (hours, capacity, skill matching) is deterministic C# exposed to
agents as tools; the LLM proposes, the code verifies. See `.claude/rules/agent-framework.md`.

## Cross-cutting decisions

| Concern | Decision | ADR |
|---|---|---|
| LLM access | `Microsoft.Extensions.AI.IChatClient`, provider chosen by configuration | [0003](adr/0003-llm-access-through-ichatclient.md) |
| HTTP API | Minimal APIs, one explicit endpoint group per feature; no mediator library | [0005](adr/0005-minimal-apis-and-explicit-use-cases.md) |
| Errors | `Result` for expected failures → RFC 7807 ProblemDetails | [0005](adr/0005-minimal-apis-and-explicit-use-cases.md) |
| Testing | xUnit v3 on Microsoft Testing Platform, Shouldly, NSubstitute; Vitest | [0004](adr/0004-testing-stack.md) |
| Build quality | Warnings as errors, analyzers, central package versions | [0006](adr/0006-strict-build-and-sdk.md) |
