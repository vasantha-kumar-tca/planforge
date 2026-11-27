# Codebase tour

Read in this order. Each entry is one place worth opening, with why.

## 1. The big picture

- [README](../README.md): what the product does and how to run it.
- [Product blueprint](product/blueprint.md): the workflow, modules and roadmap.
- [Architecture](architecture.md): projects, dependency rules, the agent workflow.

## 2. How the backend starts

- [Program.cs](../src/App/ReqMapper.Api/Program.cs): the composition root. Each layer adds itself
  with one `Add<Layer>()` call.
- [EndpointRouteBuilderExtensions.cs](../src/App/ReqMapper.Api/EndpointRouteBuilderExtensions.cs):
  every HTTP endpoint group is registered here, explicitly.
- [Infrastructure DependencyInjection.cs](../src/App/ReqMapper.Infrastructure/DependencyInjection.cs):
  where the agents library is plugged into this app.

## 3. The reusable agents library

- [Agentic architecture plan](plans/agentic-architecture.md): where to start for the agent workflow.
- [ReqMapper.Agents README](../src/Agents/ReqMapper.Agents/README.md): how any host registers it.
- [ServiceCollectionExtensions.cs](../src/Agents/ReqMapper.Agents/ServiceCollectionExtensions.cs):
  `AddReqMapperAgents()`.

## 4. The rules that keep it clean

- [DependencyRuleTests.cs](../tests/ReqMapper.ArchitectureTests/DependencyRuleTests.cs): the
  layer rules, as executable tests.
- [DesignConventionTests.cs](../tests/ReqMapper.ArchitectureTests/DesignConventionTests.cs):
  conventions the compiler cannot check.
- [.editorconfig](../.editorconfig) and [Directory.Build.props](../Directory.Build.props): style
  and analyzer rules; warnings fail the build.

## 5. The frontend

- [app.config.ts](../src/web/src/app/app.config.ts) and [app.routes.ts](../src/web/src/app/app.routes.ts):
  providers and lazy-loaded feature routes.
- [eslint.config.js](../src/web/eslint.config.js): the frontend coding rules.

## 6. Decisions

- [ADR index](adr/README.md): why things are the way they are.
- Dependency evaluations: why each third-party package was chosen, and where it may be used:
  - [document text extraction](dependencies/document-text-extraction.md)
  - [OpenAI-compatible chat client](dependencies/openai-compatible-client.md)
  - [Agent Framework workflows](dependencies/agent-framework-workflows.md)
  - [MCP client](dependencies/mcp-client.md)
  - [vector search](dependencies/vector-search.md) (next release)
