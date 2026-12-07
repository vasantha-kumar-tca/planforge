# Failure, retry and progress events

Detail for `add-workflow-checkpoint`.

## Failure and retry ([plan §4.5](../../../../docs/plans/agentic-architecture.md#45-failure-and-retry))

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
