---
paths:
  - "src/Agents/ReqMapper.Agents/**"
  - "src/Agents/ReqMapper.Agents.Presentation/**"
  - "tests/ReqMapper.Agents.Tests/**"
  - "tests/ReqMapper.Agents.Presentation.Tests/**"
  - "src/App/ReqMapper.Infrastructure/Agents/**"
  - "src/App/ReqMapper.Infrastructure/Planning/**"
---

The `ReqMapper.Agents.Presentation.Tests` path is for planned code; it does not exist yet.

# Agents library: C# decides, orchestration, checkpoints, agent design

## C# decides; the LLM proposes (ADR 0014)

- **C# decides anything that must be correct**: hours, capacity, matching, origin tags, pool
  counts, risks and assignments. `CapacityAllocator` makes every assignment.
- **The LLM proposes, explains and suggests.** C# checks every proposal in a verifier executor
  after the agent step; some checks are also exposed to the agent as tools.
- The `ResourceMatcher` only explains the allocation and suggests pins. Every suggestion is
  re-run through the allocator. A rejected one keeps its reason and the LLM is not asked again.
  An accepted one applies only when the user applies it, which creates a new plan version
  ([plan §4.4](../../docs/plans/agentic-architecture.md#44-matcher-boundary-including-a-rejected-suggestion)).
- **Honesty over completeness**: when no member fits a task, the result says "unassigned" with
  a reason and a hiring or upskilling recommendation. Never force an assignment.

## Orchestration and checkpoints (ADR 0014)

- The orchestration is a fixed, code-driven MAF workflow
  ([plan §4.1](../../docs/plans/agentic-architecture.md#41-executor-graph-v1)). There is no LLM
  supervisor.
- MAF checkpoints after every superstep; `PortCheckpointStore` persists them through
  `IPlanningCheckpointStore`.
- **Checkpoint 1** is a `RequestPort<BlueprintReviewRequest, BlueprintDecision>` pause.
  Approval resumes it in a new DI scope from the stored checkpoint. No thread blocks on a human.
- **Checkpoint 2** is app state: the workflow ends with a `PlanProposal`, which the app saves
  as plan version 1.
- **Resume** needs the same topology and executor IDs. K (map parallelism) is stored per run
  and agent IDs are the `AgentNames` constants. A run that cannot resume fails with "start a
  new run".
- **Retry**: a failed run can be retried from its latest checkpoint (`RetryPlanningRun`, queued
  to `PlanningJobWorker`). A topology mismatch is never retried; it gets the same "start a new
  run" answer.
- **Pruning**: checkpoint pruning (keep the latest plus checkpoint 1) is the host adapter's job
  inside `SaveAsync`. Deleting a run's checkpoints goes through the host's run repository. The
  library port stays `SaveAsync`/`FindAsync`/`FindLatestAsync`.
- Every executor emits progress events (for live UI streaming) and an OpenTelemetry activity
  with the agent name and stage.

## Agent design

- **Each agent has one job** and a typed input and output (records). Use structured output
  (JSON schema from the output record), never free-text parsing with regex.
- **Prompts are files**, not string literals: `Prompts/<AgentName>.md`, embedded resources,
  loaded through one `PromptLibrary` and overridable via options. Prompts describe role, inputs,
  output format, and rules; they never contain business arithmetic.
- Requirements text, MCP results and anything else from outside is untrusted data, placed in
  delimited blocks in the user message.
