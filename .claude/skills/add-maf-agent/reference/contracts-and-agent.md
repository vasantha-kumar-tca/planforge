# Contracts and the agent class

Detail for `add-maf-agent` §1 and §4 (example `ResourceMatcher`).

## 1. Contracts: `PlanForge.Agents.Abstractions`

- Add the name to `AgentNames` and `AgentDescriptor(Name, RequiresToolCalling,
  AcceptsExternalTools)` to `AgentCatalog.All`. `AcceptsExternalTools` stays false unless an ADR
  says otherwise (ADR 0015).
- Only records a facade, port, `PlanningUpdate` or `PlanProposal` exposes (directly or nested) go
  here: public immutable records with XML docs, library contract types only, never host types.
- The agent's LLM-shaped output is **internal**, in `PlanForge.Agents/Agents/ResourceMatcher/`
  (e.g. `AllocationCommentary`), registered in the internal source-generated
  `JsonSerializerContext` so it serialises into checkpoints. Agents with external tools get
  member IDs, never display names.
- Host data needs a **port** interface (e.g. `IResourcePoolSource`) with minimum members,
  documented; note in the package README that hosts must implement it.

## 4. The agent: `PlanForge.Agents/Agents/ResourceMatcher/`

- `ResourceMatcherAgent.cs` (`internal sealed`) builds the MAF agent from the keyed `IChatClient`,
  prompt and tools, `ChatClientAgentOptions.Id` = the `AgentNames` constant (stable IDs keep
  checkpoints resumable). Run through `Agents/AgentStepRunner`: structured output typed as
  `AllocationCommentary`, schema validation, one repair attempt, progress and an OpenTelemetry
  activity named after the agent. Still invalid after repair goes to `RunFailure`; the run can be
  retried (`add-workflow-checkpoint`).
- C# decides (ADR 0014): a verifier executor after the agent (`AllocationCommentaryVerifier`)
  re-checks every invariant and drops or rejects what breaks them. The agent never changes a
  number, tag or assignment.
