# PlanForge.Agents

Microsoft Agent Framework agents that turn a functional requirements document into a
technology blueprint, technical tasks, resource assignments and a skill-gap review.

## Status

Available now:

- `AddPlanForgeAgents()` registers `ISkillAliasSuggester` (`SkillAliasSuggester`) and
  `ISkillHolderCounter` (`SkillHolderCounter`), plus the options validation.
- The host must register `ISkillNameNormaliser`; startup fails without it.
- `AgentNames` and `AgentCatalog` (with `AgentDescriptor`) are published.
- Options bind to the `PlanForgeAgents` section.
- `IPlanningWorkflow` starts with an intake scope check: the `IntakeChecker` agent (keyed `IChatClient`, one structured call over a bounded sample, `IntakeCheck.MaxSampleCharacters`) classifies whether the documents describe something to build, which products they describe and where they contradict each other. C# validates those findings (`IntakeFindingValidator`) and `IntakeVerdictPolicy` decides. If the documents are not buildable, describe different products or conflict, the run ends with `ClarificationRequested` (a `ClarificationReason`, a summary and 2 to 5 questions that C# composes and that name the files). An unusable verdict continues with the warning `IntakeCheckInconclusive`. Then the Requirements Analyst reads the document in batches
  over K parallel workers and a C# reducer builds a `RequirementsDigest` of quote-verified evidence. It
  checkpoints after every round and resumes from the host's checkpoint store.
- For it the host must also register `IRequirementsDocumentSource` and `IPlanningCheckpointStore`
  (scoped or singleton, one scope per run).
- The `SolutionArchitect` agent proposes the technology blueprint. It pauses the run for the user's
  decision, then `ResumeWithBlueprintDecisionAsync` continues it. `RetryFailedRunAsync` re-runs a
  failed step from the latest checkpoint.
- After approval the `TaskDecomposer` agent (keyed `IChatClient` required, else `LlmNotConfigured`) breaks the blueprint into epics, stories and tasks (nested answer). C# verifies them (one repair round), then `IPlanAllocator` assigns them within capacity and the run ends with `PlanProposed`. A plan is a hierarchy: `PlanProposal` holds `Epics` (`E1`), `Stories` (`S1.2`, each in one epic) and `Tasks` (`T3`, each in one story). The host passes `StartPlanning.Policy`, `ProjectWeeks` and `StartPlanning.Scope` (a `PlanningPoolScope`: optional member ids plus a `BlueprintStrategy`; `PlanningPoolScope.EntirePool` is today's behaviour). Topology version is 5.
- Two in-process tools, `ListPoolSkillsTool` and `CountSkillHoldersTool`, let the architect read
  the pool's skills and holder counts.
- For the blueprint step the host must also register `IResourcePoolSource` and `ISkillAliasSource`
  (scoped, one scope per user).

Still **planned**: `IReplanningService`. Items marked "(planned)"
below describe the contract hosts will need to provide. The full design is in the
[agentic architecture plan](../../../docs/plans/agentic-architecture.md).

## Register

```csharp
services.AddChatClient(defaultClient);                          // unkeyed default, required
services.AddKeyedChatClient(AgentNames.SkillAliasSuggester, client); // optional, per agent
services.AddSingleton<ISkillNameNormaliser, YourNormaliser>();   // required: startup fails without it
services.AddScoped<IResourcePoolSource, YourPoolSource>();      // required for the blueprint step
services.AddScoped<ISkillAliasSource, YourAliasSource>();       // required for the blueprint step
services.AddPlanForgeAgents();
```

An agent with no keyed and no default client does not fail: `ISkillAliasSuggester` returns the
outcome `LlmNotConfigured`. Options (`PlanForgeAgents`: `MaxRepairAttempts`,
`MaxSuggestionInputSkills`, `PromptOverrides`) are validated at startup.

## Chat clients: what the host provides

- The library never chooses an endpoint or a model. It talks to models only through
  `Microsoft.Extensions.AI.IChatClient`.
- The host registers one **unkeyed default** `IChatClient`.
- The host may also register a **keyed** `IChatClient` under an agent's name (constants in
  `AgentNames`). Each agent resolves its keyed client and falls back to the unkeyed
  default.
- The library publishes `AgentDescriptor(Name, RequiresToolCalling, AcceptsExternalTools)` for each
  agent. The host checks at startup that an agent that calls tools gets a client that
  supports tool calling. An agent granted external tools also needs a tool-calling endpoint in its
  chain, even if it does not require tool calling ([ADR 0015](../../../docs/adr/0015-external-mcp-tools-through-a-host-port.md)).
  Only agents that accept external tools are offered host tools, such as MCP tools.
- Every agent requests structured output the same way and validates each response against its
  output record. Adapting that request to what an endpoint supports is the host's job.

PlanForge's own host builds these clients from OpenAI-compatible endpoint configuration; see
[ADR 0010](../../../docs/adr/0010-openai-compatible-endpoints-with-per-agent-models.md).

## Facades: what the library offers

The host calls these; the Application layer never sees Agent Framework types.

- `IPlanningWorkflow`: starts a planning run, resumes it after a blueprint decision or an
  interruption, retries a failed run, and streams progress and warnings. It also streams `AgentTextWritten` drafts of the architect's and decomposer's readable fields (layer, technology, rationale, epic, story and task titles) while the model writes; a draft never changes the plan and the verified result replaces it. `PlanForgeAgentsOptions.StreamedTextInterval` sets how often a line is sent. Requirements analysis, the blueprint, the task breakdown and the allocation exist so far.
- `IReplanningService` (planned): recomputes the allocation after a What-If change and streams the
  explanations and review.
- `ISkillAliasSuggester`: proposes skill alias groups for the user to confirm and returns `AliasSuggestions`.
- `ISkillHolderCounter`: counts the pool members who hold each skill, with each confirmed alias group counted as one skill.
- `IPlanAllocator`: assigns tasks to pool members within capacity. It is pure C# with no model call, so the host can call it on demand (for example when a user edits an estimate). It throws `ArgumentException` for an invalid request, for example a task with a blank `StoryId`. After the capacity rule it names the owner of each story (`AllocationResult.StoryOwners`): the member with the most assigned hours in the story, then the one with more of its tasks, then the lowest member id. Owning a story uses no capacity, and a story with no assigned task has no owner.
- `IAllocationReviewer`: reviews one plan version on demand. The Resource Matcher explains the allocation and suggests pins; C# re-runs every suggestion through the allocator, and only checked suggestions are returned. It is outside the planning workflow (ADR 0039). An optional `IAgentTextSink` receives the readable explanation text as the model writes it: a draft of whole lines so far, never suggestions, never stored.
- `IRiskReviewer`: explains the gaps and risks C# found in one plan version (`IPlanRiskAnalyzer` finds them; it is pure and model-free). The Gap & Risk Reviewer writes a sentence per finding and chooses Hire or Upskill for an unassignable task from candidates C# supplies; anything C# cannot verify is dropped. With no findings it makes no model call. An optional `IAgentTextSink` receives the draft text (ADR 0042).
- `IWhatIfParser`: turns a What-If sentence into a structured change set (`WhatIfParse`) from the roster and task names the host sends. It proposes only; the host resolves people, checks capacity and applies changes in C# (ADR 0044). An unusable reply is an outcome, never an exception.
- `ISwapSuggester`: proposes 2 to 3 alternative technologies for one blueprint layer, with the skill each needs and a reason, from the layer's current choice, the blueprint's other choices, the pool's skill names and the user's earlier turns (ADR 0054). It proposes only; C# drops unusable entries (`SwapSuggestionPolicy`) and the host counts pool holders. The option `PlanForgeAgents:SwapSuggester:MaxPoolSkillNames` caps how many skill names reach the model. An unusable reply is an outcome, never an exception.
- `IBlueprintAdvisor`: answers a question about the blueprint under review and proposes up to three changes (ADR 0055), from the blueprint, the pool's skill names and the earlier turns. It proposes only; C# drops changes to Mandated layers and unusable entries (`BlueprintAdvicePolicy`), and the host counts pool holders. Options: `PlanForgeAgents:BlueprintAdvisor:MaxPoolSkillNames` and `MaxEvidenceQuotesPerChoice`. An unusable reply is an outcome, never an exception.

## Tracing

The library creates activities and never exports them. The host listens to the source named by `PlanForgeAgentsTelemetry.ActivitySourceName` (`PlanForge.Agents`), for example with OpenTelemetry's `AddSource`. With no listener nothing is created and nothing changes.

| Span | Tags |
|---|---|
| `planforge.workflow.stage` (one per executor run) | `planforge.stage`, `planforge.executor`, `gen_ai.agent.name` (when the stage has an agent) |
| `<AgentName>` (one per agent step) | `gen_ai.agent.name`, `planforge.attempts`, `planforge.step.outcome` (`Valid`, `Repaired`, `Unusable`) |
| `planforge.external_tool.call` | `external_tool.source`, `external_tool.name`, `external_tool.argument_length`, `external_tool.outcome` |

Spans carry ids, names, enums and numbers only: never document text, prompts, tool arguments or model answers, and a failed span has a fixed description. Spans nest under the activity that is current when the host starts or resumes a run, so a host that starts one span per job gets one trace per run. The model calls themselves (`chat` spans, with the model in `gen_ai.response.model`) come from the host's `IChatClient` pipeline. The PlanForge host also tags them `planforge.llm.model`, `planforge.llm.profile`, `planforge.llm.endpoint` and `planforge.llm.chain`; the chain is the model chain's name: the agent's name when it has its own `Llm:Agents` route, otherwise `Default`. The agent itself is named on the agent step span above.

## Options

The library options, `PlanForgeAgentsOptions`, bind to the `PlanForgeAgents` configuration
section and are validated at startup. The keys and their meaning are in
[plan §3.4](../../../docs/plans/agentic-architecture.md#34-configuration-host-v1).

## Ports: what the host implements

Ports are interfaces in `PlanForge.Agents.Abstractions`. The host implements them with its own
data and registers them; the library has its own contract records, so no host type crosses the
boundary. Status is "required" (the host must register it), "optional" or "planned" (the
interface does not exist yet).

| Port | Status | Provides | Decision |
|---|---|---|---|
| `IResourcePoolSource` | required | The resource pool: members, skills, capacity; `GetSkillSnapshotAsync(memberIds, ct)` and `GetAvailabilityAsync(memberIds, ct)` take the members to read (`null` = the whole pool; a breaking change before 1.0). `GetAvailabilityAsync` adds weekly capacity, leave and confirmed aliases for the allocator. Optional `YearsOfExperience` on `MemberAvailability` and `SkillLevel` (`null` = not recorded) breaks ties between equally fitting members: fewer years first, recorded before unrecorded; new defaulted constructor parameters, so compiled consumers must rebuild | [ADR 0002](../../../docs/adr/0002-reusable-agents-library.md) |
| `IPlanningCheckpointStore` | required | Saves workflow checkpoints after every superstep and loads the latest one to resume | [ADR 0014](../../../docs/adr/0014-deterministic-planning-workflow-with-csharp-allocation.md) |
| `IRequirementsDocumentSource` | required | Paged reads of a project's requirements chunks (`CountChunksAsync`, `ReadChunksAsync`) | [ADR 0011](../../../docs/adr/0011-large-document-ingestion-pipeline.md), [ADR 0014](../../../docs/adr/0014-deterministic-planning-workflow-with-csharp-allocation.md) |
| `IExternalToolSource` | optional | Optional. Allow-listed external tools (e.g. MCP) as `ExternalTool(SourceName, AIFunction, AllowedUrlHosts)`. The Null Object default, `NoExternalToolSource`, offers none | [ADR 0015](../../../docs/adr/0015-external-mcp-tools-through-a-host-port.md) |
| `ISkillAliasSource` | required | Skill alias groups the user has confirmed, used by skill matching | [ADR 0013](../../../docs/adr/0013-confirmed-skill-aliases-for-matching.md) |
| `ISkillNameNormaliser` | required | `string ToKey(string skillName)`: turns a skill name the LLM produced into the host's skill key | [ADR 0013](../../../docs/adr/0013-confirmed-skill-aliases-for-matching.md) |

The library wraps every external tool in a guard before any agent sees it (timeouts, call caps,
URL host checks), and keeps a cited page only if a tool returned it in the same step. Limits come from `PlanForgeAgents:ExternalTools`.

### Skill keys

Skill names reach the library as **keys** made by the host. Names in the pool and alias groups
(`IResourcePoolSource`, `ISkillAliasSource`) already carry them. For names the LLM produces
(blueprint choices, task skills), the library calls `ISkillNameNormaliser.ToKey`. Inside the
library a key is an opaque string compared ordinally: the library never trims, lower-cases or
otherwise normalises a skill name itself, so the host's rule is the only one. In PlanForge the
adapter delegates to the Domain's `SkillName` value object.

### Port lifetimes and scopes (planned)

A host may register its port adapters as scoped. PlanForge does: its adapters use an
owner-filtered `DbContext` and the current user, so one DI scope serves exactly one user
([ADR 0012](../../../docs/adr/0012-single-user-v1-with-ownership-seam.md)). The library
therefore:

- never captures a port in a singleton (no port in the constructor of a singleton service and
  no port stored in a static or cached field);
- resolves ports from the DI scope of the current operation: agents and the workflow run inside
  a scope the host creates (an HTTP request or a background job), one user per scope;
- never resolves a port from the root service provider and never shares one scope between
  runs of different users.

A stateless port such as `ISkillNameNormaliser` may be registered as a singleton by the host;
the library still treats it like any other port and does not depend on its lifetime.
