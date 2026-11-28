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

### The LLM provider

- [LlmServiceCollectionExtensions.cs](../src/App/ReqMapper.Infrastructure/Ai/LlmServiceCollectionExtensions.cs): `AddReqMapperLlm()`, which registers one keyed `IChatClient` per agent from `Llm:` config.
- [LlmChatClientFactory.cs](../src/App/ReqMapper.Infrastructure/Ai/LlmChatClientFactory.cs): builds each agent's client chain from generic OpenAI-compatible endpoints.
- [LlmEndpointRegistry.cs](../src/App/ReqMapper.Infrastructure/Ai/LlmEndpointRegistry.cs): the named endpoints and the model each one offers.
- [FallbackChatClient.cs](../src/App/ReqMapper.Infrastructure/Ai/Middleware/FallbackChatClient.cs): tries the next endpoint in an agent's chain when one fails (FR-16).
- [LlmEndpointProbe.cs](../src/App/ReqMapper.Infrastructure/Ai/LlmEndpointProbe.cs) and [LlmEndpointHealthCheck.cs](../src/App/ReqMapper.Infrastructure/Ai/LlmEndpointHealthCheck.cs): the startup probe of each endpoint and its health check.
- [LlmOptions.cs](../src/App/ReqMapper.Infrastructure/Ai/Options/LlmOptions.cs) and [LlmOptionsValidator.cs](../src/App/ReqMapper.Infrastructure/Ai/Options/LlmOptionsValidator.cs): the typed `Llm:` settings and the checks that fail startup on bad values.
- [LLM user secrets example](setup/llm-user-secrets.example.json): how to put endpoint keys in user secrets, not in checked-in settings. The [README](../README.md) has the matching section.
- [LlmRegistrationTests.cs](../tests/ReqMapper.Infrastructure.Tests/Ai/LlmRegistrationTests.cs): the tests that show how the per-agent clients are wired.
- Decisions: [ADR 0010](adr/0010-openai-compatible-endpoints-with-per-agent-models.md) and [ADR 0017](adr/0017-opt-in-llm-configuration-outside-checked-in-settings.md).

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

## 7. The Claude workspace

How the Claude agent team is run. Start with the agents and rules, then the hooks that keep the team on track.

- [Agent files](../.claude/agents/): one file per agent, with its model, tools and what it owns.
- [Skills](../.claude/skills/): the step-by-step recipes each agent preloads.
- [Rules](../.claude/rules/): the coding and documentation standards, loaded for the files they cover.
- [settings.json](../.claude/settings.json): which hooks run on which Claude Code events.
- [guard-protected-files.mjs](../.claude/hooks/guard-protected-files.mjs): blocks edits to secrets, generated output, lock files and the progress record.
- [format-file.mjs](../.claude/hooks/format-file.mjs): formats each file Claude just edited, with dotnet format or Prettier.
- [progress-model.mjs](../.claude/hooks/progress-model.mjs): pure logic for the phase, interrupted runs and the digest; start here for the hooks.
- [progress-store.mjs](../.claude/hooks/progress-store.mjs): reads and writes the progress record on disk.
- [review-gate.mjs](../.claude/hooks/review-gate.mjs): decides whether a review may start.
- [record-agent-run.mjs](../.claude/hooks/record-agent-run.mjs): closes each subagent run in the progress record.
- [session-digest.mjs](../.claude/hooks/session-digest.mjs): gives a new, resumed or cleared session its short status digest.
- [verify-subagent.mjs](../.claude/hooks/verify-subagent.mjs) and [subagent-gate.mjs](../.claude/hooks/subagent-gate.mjs): stop a dev agent from finishing while its own checks are red.
- [checks.mjs](../.claude/hooks/checks.mjs) and [check-runner.mjs](../.claude/hooks/check-runner.mjs): the shared build, lint and test checks.
- [step-runner.mjs](../.claude/hooks/step-runner.mjs): runs one shell command with a timeout and kills its whole process tree.
- [lib.mjs](../.claude/hooks/lib.mjs): shared helpers that read hook input and map paths to the repository.
- [verify-on-stop.mjs](../.claude/hooks/verify-on-stop.mjs): runs the checks when a turn ends.
- [Hook tests](../.claude/hooks/tests/): run with `node --test ".claude/hooks/tests/*.test.mjs"`.
- Progress sheet: `.claude/progress/<branch-slug>.md` is a git-ignored sheet of the branch's agent runs, rendered by the hooks beside its JSON record. Read it, never edit it by hand.
- [ADR 0022](adr/0022-token-budget-workflow-for-the-agent-team.md): why the agent team records its runs and budgets its context.
- [Credit optimisation plan](plans/credit-optimisation.md): the design and work breakdown behind the hooks.
