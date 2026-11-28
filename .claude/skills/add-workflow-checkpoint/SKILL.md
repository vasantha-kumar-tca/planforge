---
name: add-workflow-checkpoint
description: Recipe for a step or human checkpoint in the ReqMapper planning workflow - MAF executors, verifiers, IPlanningCheckpointStore, RequestPort pause, failure/retry, PlanningUpdate events, tests.
context: fork
agent: ai-agent-engineer
---

# Add a workflow step or checkpoint

## Task

$ARGUMENTS

Location: `src/Agents/ReqMapper.Agents/Workflow/`, executors in `Workflow/Executors/`. Contracts
(message records, `PlanningUpdate`, facades, `IPlanningCheckpointStore`) in
`ReqMapper.Agents.Abstractions`. Design: ADR 0014 and
[plan §4](../../../docs/plans/agentic-architecture.md#4-flow).

## Workflow model

- Fixed MAF graph (`WorkflowBuilder`, executors, edges) built fresh per run by
  `PlanningWorkflowFactory`. No LLM supervisor. Check the pinned MAF version for API names.
- Each agent executor is followed by a C# verifier executor. A new step goes into the graph in
  [plan §4.1](../../../docs/plans/agentic-architecture.md#41-executor-graph-v1); update that diagram
  in the same change.
- `IPlanningWorkflow` (Abstractions): `StartAsync`, `ResumeWithBlueprintDecisionAsync`,
  `ResumeAfterInterruptionAsync`, `IAsyncEnumerable<PlanningUpdate> RetryFailedRunAsync(PlanningRunId
  runId, CancellationToken cancellationToken)`, each yielding `PlanningUpdate`s, plus `int
  TopologyVersion { get; }` (bump when executors or edges change; stored per run). Signatures:
  [plan §3.1](../../../docs/plans/agentic-architecture.md#31-ports-and-facades-abstractions).
  Re-planning after a What-If goes through `IReplanningService`. The facade maps MAF events to
  `PlanningUpdate`; no MAF type crosses into Application.
- Executor and agent IDs are stable (`AgentNames`), K is stored per run: a checkpoint resumes only
  with the same topology and IDs.

## Checkpoints

- MAF checkpoints every superstep; `PortCheckpointStore` persists via `IPlanningCheckpointStore`.
  Stateful executors save and restore in their checkpoint hooks.
- **Checkpoint 1**: `RequestPort<BlueprintReviewRequest, BlueprintDecision>` pause. The run object
  ends; approval resumes it in a new DI scope from the stored checkpoint. Never wait on a human
  inside a running task.
- **Checkpoint 2** is app state: the workflow ends with a `PlanProposal`, saved as plan version 1.
- A run that cannot be restored (topology changed) fails with "start a new run": never retried or
  resumed.
- Validate human decisions like any input: a Mandated swap needs confirmation, a swapped
  technology is re-tagged by C#, an allocation change is re-run through `CapacityAllocator`.

## Failure and retry ([plan §4.5](../../../docs/plans/agentic-architecture.md#45-failure-and-retry))

- Every expected failure (failed chunks after retry pass, invalid answer or task cycle after
  repair) is a message to `RunFailure` carrying the failed step's input. It keeps it as
  checkpointed state, yields `RunFailed`, waits on an internal `RequestPort<RetryOffer,
  RetryAccepted>`.
- `RetryFailedRunAsync` restores the latest checkpoint and answers the `RetryOffer`; `RunFailure`
  re-sends the input with a fresh repair budget (map step: only the failed chunk positions).
- After an unexpected exception there is no offer: re-run the latest checkpoint.
- A process restart resumes Running runs (`ResumeAfterInterruptionAsync`), never Failed ones.

## Progress events

Each executor emits `PlanningProgressEvent` (custom `WorkflowEvent`) on entry and exit, mapped to
`StageProgressed`. A step warning (e.g. failed external tool call) is `PlanningWarningEvent`,
mapped to `StepWarning`. The host streams updates over SSE. Start an OpenTelemetry activity per
step with agent name and stage.

## Tests

`tests/ReqMapper.Agents.Tests/Workflow/` with a fake `IChatClient`: full run to checkpoint 1;
resume with a decision in a new facade instance from an in-memory `IPlanningCheckpointStore`;
decisions re-validated; unrestorable run fails clearly; failed run retried in a new facade
instance analyses only failed chunks; progress and warning events in order. Full list:
[plan §9](../../../docs/plans/agentic-architecture.md#9-tests).
