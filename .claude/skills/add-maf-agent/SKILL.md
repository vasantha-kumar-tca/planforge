---
name: add-maf-agent
description: Recipe for adding or changing an agent in the reusable ReqMapper agents library (src/Agents) with Microsoft Agent Framework - typed contracts in Abstractions, prompt as embedded markdown, deterministic tools, registration in AddReqMapperAgents, wiring into the planning workflow, and tests with a fake IChatClient. Use for the Solution Architect, Task Decomposer, Resource Matcher, Gap Reviewer, Presentation agents or any new agent or tool.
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

- `Planning/ResourceMatching/ResourceMatchingRequest.cs` and `ResourceMatchingResult.cs`:
  immutable records with XML docs. Use only library contract types (e.g. `PoolMember`,
  `TechnicalTask`), never host types.
- If the agent needs host data, add a **port** interface (e.g. `IResourcePoolSource`) with the
  minimum members, documented, and note in the package README that hosts must implement it.

## 2. Deterministic tools: `ReqMapper.Agents/Tools/`

- One class per tool, `internal sealed`, pure logic with an interface if the agent depends on it
  (e.g. `ICapacityCalculator`). Examples: remaining capacity per member, skill fit score,
  over-allocation check.
- Expose to the agent as a function tool (MAF/`Microsoft.Extensions.AI` `AIFunction`) through a
  thin adapter; the adapter validates arguments and returns structured results or clear errors.
- Exhaustive unit tests in `tests/ReqMapper.Agents.Tests/Tools/`.

## 3. Prompt: `ReqMapper.Agents/Prompts/ResourceMatcher.md`

- Sections: Role, Inputs, Tools available and when to call them, Output format (refers to the
  JSON schema), Rules (e.g. "never assign a task to a member without the required skill; report
  it as unassigned with a reason").
- Mark as an embedded resource in the csproj (`<EmbeddedResource Include="Prompts\*.md" />`),
  load via the prompt library, allow override through `ReqMapperAgentsOptions`.

## 4. The agent: `ReqMapper.Agents/ResourceMatcher/`

- `ResourceMatcherAgent.cs` (`internal sealed`): builds the MAF agent from the injected
  `IChatClient`, prompt and tools; requests **structured output** typed as
  `ResourceMatchingResult`; validates the output against tool-checked invariants and fails
  clearly if they are broken.
- Emit progress events and an OpenTelemetry activity named after the agent.

## 5. Registration and workflow

- Register the agent and its tools in `ServiceCollectionExtensions.AddReqMapperAgents` with
  `TryAdd*`.
- Add the step to `Workflow/` in the right position; if it ends at a human checkpoint, persist
  state through `ICheckpointStore`.

## 6. Tests: `tests/ReqMapper.Agents.Tests/ResourceMatcher/`

- Fake `IChatClient` returning canned structured responses (valid, invalid JSON, invariant-
  breaking) to test prompt assembly, tool invocation and failure handling.
- No real LLM in tests.

## 7. Host side (if a port was added)

Ask `backend-dev` (or do it if you own the step) to implement the adapter in
`src/App/ReqMapper.Infrastructure/Agents/` and register it.

## 8. Verify

`dotnet build ReqMapper.slnx` and `dotnet test --solution ReqMapper.slnx` green; update the
package README if registration or ports changed.
