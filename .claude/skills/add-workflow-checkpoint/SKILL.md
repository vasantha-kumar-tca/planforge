---
name: add-workflow-checkpoint
description: Use when adding a planning workflow step or human checkpoint (executors, verifiers, checkpoint store, retry, progress events, tests).
---

# Add a workflow step or checkpoint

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

## Failure, retry and progress events

Expected failures go to `RunFailure` and wait on a `RetryOffer` port; progress and warnings are
`PlanningProgressEvent`/`PlanningWarningEvent` mapped to `PlanningUpdate`. Rules:
[reference/failure-and-progress.md](reference/failure-and-progress.md).

## Tests

`tests/ReqMapper.Agents.Tests/Workflow/` with a fake `IChatClient`: full run to checkpoint 1;
resume with a decision in a new facade instance from an in-memory `IPlanningCheckpointStore`;
decisions re-validated; unrestorable run fails clearly; failed run retried in a new facade
instance analyses only failed chunks; progress and warning events in order. Full list:
[plan §9](../../../docs/plans/agentic-architecture.md#9-tests).
