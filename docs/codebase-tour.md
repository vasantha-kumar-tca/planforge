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
- [StructuredOutputChatClient.cs](../src/App/ReqMapper.Infrastructure/Ai/Middleware/StructuredOutputChatClient.cs): adapts each agent's structured-output request to what the endpoint supports.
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

## 4. Skill aliases

Free-text skills count as one skill only when the user has confirmed an alias group (ADR 0013).
Read the domain first, then the library facade, then the request path.

- [SkillAliasGroup.cs](../src/App/ReqMapper.Domain/SkillAliases/SkillAliasGroup.cs): the aggregate: skill names that mean the same skill, with a status of Suggested, Confirmed or Rejected; only confirmed groups change matching.
- [ConfirmedAliasGroups.cs](../src/App/ReqMapper.Domain/SkillAliases/ConfirmedAliasGroups.cs): one owner's confirmed groups, used to check that a group being confirmed, created or edited shares no skill with another confirmed group.
- [AliasGroupDefinition.cs](../src/App/ReqMapper.Domain/SkillAliases/AliasGroupDefinition.cs): a validated canonical name and aliases; `Create` reports every broken rule at once (no aliases, too many, two names with the same key).
- [ISkillHolderCounter.cs](../src/Agents/ReqMapper.Agents.Abstractions/Matching/ISkillHolderCounter.cs): the library contract that counts pool members per skill, with each confirmed group counted as one skill.
- [ISkillAliasSuggester.cs](../src/Agents/ReqMapper.Agents.Abstractions/SkillAliases/ISkillAliasSuggester.cs) and [AliasSuggestions.cs](../src/Agents/ReqMapper.Agents.Abstractions/SkillAliases/AliasSuggestions.cs): the facade that proposes alias groups, and the result it returns.
- [SkillMatcher.cs](../src/Agents/ReqMapper.Agents/Matching/SkillMatcher.cs): matches requirement skills to pool members through the confirmed groups.
- [SkillHolderCounter.cs](../src/Agents/ReqMapper.Agents/Matching/SkillHolderCounter.cs): the deterministic counts behind the holder numbers.
- [SkillAliasSuggester.cs](../src/Agents/ReqMapper.Agents/Agents/SkillAliasSuggester/SkillAliasSuggester.cs): the facade that asks the model for alias proposals.
- [AliasProposalVerifier.cs](../src/Agents/ReqMapper.Agents/Agents/SkillAliasSuggester/AliasProposalVerifier.cs): checks each proposed group in C#, because the LLM proposes and C# decides.
- [SkillAliasSuggester prompt](../src/Agents/ReqMapper.Agents/Prompts/SkillAliasSuggester.md): the instructions the model follows when it suggests alias groups.
- [Skill alias use cases](../src/App/ReqMapper.Application/SkillAliases/): the eight use cases that list, suggest, create, confirm, reject, update and delete groups, and list pool skills.
- [IConfirmedGroupsChange.cs](../src/App/ReqMapper.Application/SkillAliases/IConfirmedGroupsChange.cs): the owner's exclusive right to change confirmed groups while the overlap check and save run; `CommitAsync` saves, disposing without it rolls back (ADR 0024).
- [ConfirmedGroupsChange.cs](../src/App/ReqMapper.Infrastructure/Persistence/Repositories/ConfirmedGroupsChange.cs): the per-owner lock that stops two changes to one user's groups from racing.
- [SkillAliasEndpoints.cs](../src/App/ReqMapper.Api/Endpoints/SkillAliases/SkillAliasEndpoints.cs): the HTTP routes for skill aliases.
- Decisions: [ADR 0013](adr/0013-confirmed-skill-aliases-for-matching.md), [ADR 0023](adr/0023-application-calls-on-demand-library-facades.md) and [ADR 0024](adr/0024-serialise-confirmed-alias-group-changes-per-owner.md).

## 5. The rules that keep it clean

- [DependencyRuleTests.cs](../tests/ReqMapper.ArchitectureTests/DependencyRuleTests.cs): the
  layer rules, as executable tests.
- [DesignConventionTests.cs](../tests/ReqMapper.ArchitectureTests/DesignConventionTests.cs):
  conventions the compiler cannot check.
- [.editorconfig](../.editorconfig) and [Directory.Build.props](../Directory.Build.props): style
  and analyzer rules; warnings fail the build.

## 6. The frontend

- [app.config.ts](../src/web/src/app/app.config.ts) and [app.routes.ts](../src/web/src/app/app.routes.ts):
  providers and lazy-loaded feature routes.
- [SkillsAliasesSection](../src/web/src/app/features/resource-pool/pages/skills-aliases-section/skills-aliases-section.component.ts): the resource pool page section where users review and confirm skill alias groups.
- [SkillsPanel](../src/web/src/app/features/resource-pool/components/skills-panel/skills-panel.component.ts): lists the pool's skills beside the alias groups.
- [AliasSuggestions](../src/web/src/app/features/resource-pool/components/alias-suggestions/alias-suggestions.component.ts): shows the model's proposed groups for the user to confirm or reject.
- [AliasGroupForm](../src/web/src/app/features/resource-pool/components/alias-group-form/alias-group-form.component.ts): the form that creates or edits one alias group.
- [SkillAliasStore](../src/web/src/app/features/resource-pool/data-access/skill-alias.store.ts): the signal store that holds alias state and calls the API.
- [eslint.config.js](../src/web/eslint.config.js): the frontend coding rules.

## 7. Decisions

- [ADR index](adr/README.md): why things are the way they are.
- Dependency evaluations: why each third-party package was chosen, and where it may be used:
  - [document text extraction](dependencies/document-text-extraction.md)
  - [OpenAI-compatible chat client](dependencies/openai-compatible-client.md)
  - [Agent Framework workflows](dependencies/agent-framework-workflows.md)
  - [MCP client](dependencies/mcp-client.md)
  - [vector search](dependencies/vector-search.md) (next release)

## 8. The Claude workspace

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
