---
name: add-maf-agent
description: Recipe for adding or changing an agent in the reusable ReqMapper agents library (src/Agents) with Microsoft Agent Framework - typed contracts in Abstractions, prompt as embedded markdown, deterministic tools, registration in AddReqMapperAgents, wiring into the planning workflow, and tests with a fake IChatClient. Use for the Solution Architect, Task Decomposer, Resource Matcher, Gap & Risk Reviewer, Presentation agents or any new agent or tool.
context: fork
agent: ai-agent-engineer
---

# Add an agent to the agents library

## Task

$ARGUMENTS

(If no task is given above, apply this skill to the task in your brief.)

Example: `ResourceMatcher`. Replace names. Read `.claude/rules/agent-framework.md` first and
check current MAF documentation for any API you are not sure of.

## 1. Contracts: `ReqMapper.Agents.Abstractions`

- Add the agent's name to `AgentNames` and its
  `AgentDescriptor(Name, RequiresToolCalling, AcceptsExternalTools)` to `AgentCatalog.All`.
  `AcceptsExternalTools` stays false unless an ADR says otherwise (ADR 0015).
- Only records that a facade, a port, `PlanningUpdate` or `PlanProposal` exposes (directly or
  nested) go here, as public immutable records with XML docs (e.g. `AllocationResult`, which the
  `AllocationRecomputed` update exposes). Use only library contract types, never host types.
- The agent's LLM-shaped output is **internal** and lives with the agent: `AllocationCommentary`
  goes in `ReqMapper.Agents/Agents/ResourceMatcher/`, registered in the internal
  source-generated `JsonSerializerContext` so it serialises into checkpoints. Agents with
  external tools get member IDs, never display names.
- If the agent needs host data, add a **port** interface (e.g. `IResourcePoolSource`) with the
  minimum members, documented, and note in the package README that hosts must implement it.

## 2. Deterministic logic and tools

- The logic lives in its area folder (`Matching/`, `Allocation/`, `Tasks/`, `Risk/` ...), one
  class per rule, `internal sealed`, pure logic with an interface if the agent depends on it
  (e.g. `ICapacityCalculator`). Examples: remaining capacity per member, skill fit score,
  over-allocation check.
- Expose it to the agent, if the agent needs it, as a function tool (`AIFunction`) through a
  thin adapter in `Tools/`; the adapter validates arguments and returns structured results or
  clear errors.
- Exhaustive unit tests in `tests/ReqMapper.Agents.Tests/` (logic per area, adapters in `Tools/`).

## 3. Prompt: `ReqMapper.Agents/Prompts/ResourceMatcher.md`

- Sections: Role, Inputs, Tools available and when to call them, Output format (refers to the
  JSON schema), Rules (e.g. "explain only assignments that are in the allocation; to propose a
  change, suggest a pin and check it with `check_allocation_adjustment` first").
- Mark as an embedded resource in the csproj (`<EmbeddedResource Include="Prompts\*.md" />`),
  load via the prompt library, allow override through `ReqMapperAgentsOptions`.

## 4. The agent: `ReqMapper.Agents/Agents/ResourceMatcher/`

- `ResourceMatcherAgent.cs` (`internal sealed`): builds the MAF agent from the keyed
  `IChatClient`, prompt and tools, with `ChatClientAgentOptions.Id` set to the `AgentNames`
  constant (stable IDs keep checkpoints resumable). Run it through `Agents/AgentStepRunner`,
  which requests **structured output** typed as `AllocationCommentary`, validates the schema,
  makes the repair attempt, and emits progress and an OpenTelemetry activity named after the
  agent. An answer that is still invalid after the repair goes to `RunFailure`, and the run can
  be retried (see `add-workflow-checkpoint`).
- C# decides (ADR 0014): a verifier executor after the agent (here
  `AllocationCommentaryVerifier`) re-checks every invariant and drops or rejects what breaks
  them. The agent never changes a number, tag or assignment.

## 5. Registration and workflow

- Register the agent and its tools in `ServiceCollectionExtensions.AddReqMapperAgents` with
  `TryAdd*`.
- Add the agent executor and its verifier to `Workflow/Executors/` and the graph in the right
  position (`add-workflow-checkpoint`). Checkpoints are MAF's, persisted through
  `IPlanningCheckpointStore`.

## 6. Tests: `tests/ReqMapper.Agents.Tests/Agents/ResourceMatcher/`

- Fake `IChatClient` returning canned structured responses (valid, invalid JSON, invariant-
  breaking) to test prompt assembly, tool invocation and failure handling.
- No real LLM in tests.

## 7. Host side (if a port was added)

Ask `backend-dev` (or do it if you own the step) to implement the adapter in
`src/App/ReqMapper.Infrastructure/Agents/` and register it.

## 8. Verify

`dotnet build ReqMapper.slnx` and `dotnet test --solution ReqMapper.slnx` green; update the
package README if registration or ports changed.
