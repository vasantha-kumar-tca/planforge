---
name: add-workflow-checkpoint
description: AI-agent-engineer recipe for the ReqMapper planning workflow and its human-in-the-loop checkpoints - workflow steps and states, pausing at Checkpoint 1 (tech blueprint) and Checkpoint 2 (allocation), persisting and resuming through ICheckpointStore, applying human overrides, progress events for live UI streaming, and tests.
context: fork
agent: ai-agent-engineer
---

# Add a workflow step or checkpoint

## Task

$ARGUMENTS

(If no task is given above, apply this skill to the task in your brief.)

Location: `src/Agents/ReqMapper.Agents/Workflow/`. Contracts in
`ReqMapper.Agents.Abstractions/Workflow/`.

## Model the workflow explicitly

- `PlanningRunState` (record): run ID, current `PlanningStage` enum
  (`AwaitingBlueprintApproval`, `AwaitingAllocationApproval`, `Completed`, `Failed`), and the
  outputs produced so far (blueprint, tasks, allocation, gap report).
- `IPlanningWorkflow` facade (Abstractions): `StartAsync(request)`,
  `ApproveBlueprintAsync(runId, overrides)`, `ApplyWhatIfAsync(runId, instruction)`,
  `FinaliseAsync(runId)`, `GetAsync(runId)`; each returns the new state.
- Use Microsoft Agent Framework workflow primitives where they fit (check current docs for the
  pinned version); keep stage transitions visible in one place either way.

## Checkpoints

- A checkpoint **ends** the call: persist state through `ICheckpointStore` and return. Never wait
  on a human inside a running task.
- Resuming loads state, validates the transition (e.g. you cannot approve allocation while
  awaiting blueprint approval → `Result` error), applies human overrides, and continues.
- Human overrides are validated like any input: an overridden technology must be known; an
  allocation edit is re-checked by the capacity tools.

## Progress events

Each step publishes `PlanningProgress` (run ID, stage, agent name, message, percent) through
an `IPlanningProgressSink` port (the host streams it to the UI via SSE). Also start an
OpenTelemetry activity per step.

## Tests

`tests/ReqMapper.Agents.Tests/Workflow/`: every allowed and forbidden transition, persistence
and resume with an in-memory `ICheckpointStore`, overrides re-validated, progress events emitted
in order. Agents are faked.
