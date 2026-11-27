---
name: add-workflow-checkpoint
description: AI-agent-engineer recipe for the ReqMapper planning workflow and its human-in-the-loop checkpoint - fixed MAF workflow executors and verifiers, MAF checkpoints persisted through IPlanningCheckpointStore, pausing at Checkpoint 1 (tech blueprint) with a RequestPort and resuming in a new scope, ending with a PlanProposal (Checkpoint 2 is app state), PlanningUpdate events for live UI streaming, and tests.
context: fork
agent: ai-agent-engineer
---

# Add a workflow step or checkpoint

## Task

$ARGUMENTS

(If no task is given above, apply this skill to the task in your brief.)

Location: `src/Agents/ReqMapper.Agents/Workflow/`, executors in `Workflow/Executors/`.
Contracts (message records, `PlanningUpdate`, facades, `IPlanningCheckpointStore`) in
`ReqMapper.Agents.Abstractions`. Design: ADR 0014 and
[plan §4](../../../docs/plans/agentic-architecture.md#4-flow); read
`.claude/rules/agent-framework.md` first.

## Model the workflow explicitly

- The workflow is a fixed MAF graph (`WorkflowBuilder`, executors, edges), built fresh per run
  by `PlanningWorkflowFactory`. There is no LLM supervisor. Check the pinned MAF version for
  exact API names.
- Each agent executor is followed by a C# verifier executor. A new step goes into the graph in
  [plan §4.1](../../../docs/plans/agentic-architecture.md#41-executor-graph-v1); change that
  diagram in the same change.
- `IPlanningWorkflow` facade (Abstractions): `StartAsync`, `ResumeWithBlueprintDecisionAsync`,
  `ResumeAfterInterruptionAsync` and
  `IAsyncEnumerable<PlanningUpdate> RetryFailedRunAsync(PlanningRunId runId,
  CancellationToken cancellationToken)`, each yielding `PlanningUpdate`s, plus `int TopologyVersion { get; }` (bumped whenever
  executors or edges change; stored with each run). Signatures:
  [plan §3.1](../../../docs/plans/agentic-architecture.md#31-ports-and-facades-abstractions).
  Re-planning after a What-If
  change goes through `IReplanningService`, not this facade. The facade maps MAF events to
  `PlanningUpdate`; no MAF type crosses into Application.
- Executor and agent IDs are stable (`AgentNames` constants), and K is stored per run, because a
  checkpoint resumes only with the same topology and IDs.

## Checkpoints

- MAF checkpoints after every superstep; `PortCheckpointStore` persists them through
  `IPlanningCheckpointStore`. Executors with state save and restore it in their checkpoint hooks.
- **Checkpoint 1** is a `RequestPort<BlueprintReviewRequest, BlueprintDecision>` pause. The run
  object ends; approval resumes it in a new DI scope from the stored checkpoint. Never wait on a
  human inside a running task.
- **Checkpoint 2** is app state, not a workflow pause: the workflow ends with a `PlanProposal`,
  which the app saves as plan version 1.
- A run that cannot be restored (topology changed) fails with "start a new run".
- Human decisions are validated like any input: a Mandated swap needs confirmation, a swapped
  technology is re-tagged by C#, an allocation change is re-run through `CapacityAllocator`.

## Failure and retry

Details: [plan §4.5](../../../docs/plans/agentic-architecture.md#45-failure-and-retry).

- Every expected failure (failed chunks after the retry pass, an invalid answer after repair, a
  task cycle after repair) is a message to the `RunFailure` executor carrying the failed step's
  input. `RunFailure` keeps it as checkpointed state, yields `RunFailed` and waits on an
  internal `RequestPort<RetryOffer, RetryAccepted>`.
- `RetryFailedRunAsync` restores the latest checkpoint and answers the pending `RetryOffer`;
  `RunFailure` re-sends the failed step's input with a fresh repair budget. For the map step
  that is only the failed chunk positions.
- After an unexpected exception there is no pending offer: the latest checkpoint (the one before
  the failing superstep) is re-run.
- A process restart resumes Running runs (`ResumeAfterInterruptionAsync`) but never retries
  Failed ones.
- A topology version mismatch is never retried or resumed: the answer is "start a new run".

## Progress events

Each executor emits a `PlanningProgressEvent` (a custom MAF `WorkflowEvent`) on entry and exit,
which the facade maps to `StageProgressed`. A step warning (for example a failed external tool
call recorded in the step's ledger) is a separate `PlanningWarningEvent`, which the facade maps
to `StepWarning`. The host streams the `PlanningUpdate`s to the UI via SSE. Also start an
OpenTelemetry activity per step with agent name and stage.

## Tests

`tests/ReqMapper.Agents.Tests/Workflow/`: full run to checkpoint 1; resume with a decision in a
new facade instance from a checkpoint in an in-memory `IPlanningCheckpointStore`; decisions
re-validated; a run that cannot be restored fails clearly; a failed run retried with
`RetryFailedRunAsync` in a new facade instance analyses only the failed chunks; progress and
warning events in order. Agents are
faked with a fake `IChatClient`. Full list:
[plan §9](../../../docs/plans/agentic-architecture.md#9-tests).
