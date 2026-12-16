# 0014. A deterministic planning workflow, where C# assigns and the LLM explains

- **Status**: Accepted (gate 1, 2026-11-27); superseded in part by
  [0043](0043-linear-plan-version-history-with-restore-as-a-frozen-copy.md) (replan workflow)
- **Date**: 2026-11-27
- **Supersedes in part**: [ADR 0011](0011-large-document-ingestion-pipeline.md) (port shape):
  its streamed `IRequirementsDocumentSource` becomes a paged one; the rest of ADR 0011 stands.
- **Extends**: [ADR 0002](0002-reusable-agents-library.md) (not superseded). It renames ADR
  0002's example port `ICheckpointStore` to `IPlanningCheckpointStore`.

## Context

The planning run reads every chunk of the project's documents, builds a tech blueprint, waits
for the user at checkpoint 1, then breaks the work into tasks, assigns them to people and
reviews gaps and risks ([blueprint](../product/blueprint.md) FR-8 to FR-15). The order of the
steps is fixed and known in advance. A run can take minutes (hundreds of map calls), must
survive a restart, and must never hold a thread while a human decides. Assignments must be
reproducible: the same pool, aliases and tasks always give the same result (FR-3, NFR-5), and
nobody may exceed their available hours (FR-12). An LLM cannot guarantee either.

## Decision

- **Code-driven orchestration.** We build the run as a Microsoft Agent Framework (MAF)
  workflow (`WorkflowBuilder`, executors, edges), not as an LLM supervisor that picks the next
  agent. Each agent is one executor with one job, a typed input and a structured, schema-checked
  output. A C# verifier executor follows every agent executor and rejects or corrects what breaks
  an invariant. The executor graph is in the [plan](../plans/agentic-architecture.md#41-executor-graph-v1).
- **Map step with fan-out and fan-in.** A `ChunkBatcher` reads the next batch of chunks
  through `IRequirementsDocumentSource` and fans out to K Requirements Analyst workers (K from
  options, recorded with the run). Each worker verifies its quotes against its own chunk at
  once. A fan-in barrier collects the evidence; a switch loops back for the next batch or moves
  on to the reducer. One batch per superstep means a checkpoint after every batch, so a restart
  loses at most one batch.
- **The document source is paged.** ADR 0011 declared `IRequirementsDocumentSource` as one
  stream of all chunks (`IAsyncEnumerable<RequirementsChunk>`). We replace that shape with
  `CountChunksAsync(project)` and `ReadChunksAsync(project, after, maxCount)`. A checkpoint
  must hold a position: a stream cannot be saved and reopened halfway, but a `ChunkPosition`
  can. The count also gives the progress total. The rest of ADR 0011 stands.
- **Checkpoint 1 is a `RequestPort`.** The verified blueprint is sent to a
  `RequestPort<BlueprintReviewRequest, BlueprintDecision>`. MAF saves the pending request in
  the checkpoint; the host stores it through the `IPlanningCheckpointStore` port and ends the
  request. The port was called `ICheckpointStore` in ADR 0002; it is renamed because MAF has its
  own `ICheckpointStore<TStoreObject>`, which our MAF adapter (`PortCheckpointStore`) uses.
  Approval resumes the run from that checkpoint in a new DI scope and sends the decision as the
  response.
- **Checkpoint 2 is application state.** The workflow ends by yielding a `PlanProposal`; the
  app saves it as plan version 1. What-If changes and estimate edits run a short **replan
  workflow** (allocator, matcher, risk analyzer, reviewer) built from the same executor classes.
  Plan versions (FR-15) are app data, so there is no reason to keep a run paused for days.
  After a What-If change the C# numbers are shown first; the explanations and the review are
  then refreshed automatically and streamed to the UI.
- **C# assigns; the Resource Matcher agent explains.** A deterministic `CapacityAllocator` in
  the library assigns tasks: available hours per FR-12, qualification through `SkillMatcher`
  (ADR 0013), pins first, then the scarcest task first, specialists before multi-skilled
  members (so multi-skilled people stay free for tasks only they can do), ordinal tie-breaks on
  IDs, splits no smaller than the minimum split portion, and all-or-nothing per task (a task is
  assigned in full or left *unassigned* with a reason code; it is never partly assigned). The
  exact rule is in the
  [plan](../plans/agentic-architecture.md#43-the-allocation-rule-deterministic-adr-0014).
  The Resource Matcher agent then gets the result as data. It returns (a) one explanation
  per assignment and per unassigned task, keyed by IDs, and (b) optional **suggestions**, each
  expressed as a pin (`task → member, hours`). It may test a suggestion with the
  `check_allocation_adjustment` tool.
- **The boundary.** The agent's output never changes an assignment. `AllocationCommentaryVerifier`
  drops explanations whose task or member ID is unknown or does not match the allocation, and
  re-runs the allocator with each suggested pin. A suggestion that breaks an invariant, or that
  makes any other task unassigned, is **rejected** with a reason code and kept in the plan's
  *Rejected suggestions* list (visible in the UI and traces); the LLM is not asked again. An
  accepted suggestion is shown at the allocation board; the user applies it as a pin change set,
  which creates a new plan version (FR-14, FR-15). So a plan version is always a pure function
  of its inputs.
- **Repair is bounded.** A schema-invalid response is retried once with the validation errors
  (`PlanForgeAgents:MaxRepairAttempts`, default 1). A task graph with a cycle goes back to the Task
  Decomposer once with the cycle named, then the run fails with a clear message.
- **A failed run can be retried.** Every expected failure (chunks still failing after the
  retry pass, an invalid answer after repair, a task cycle after repair) goes to one
  `RunFailure` executor. It yields the failure and then waits on a
  `RequestPort<RetryOffer, RetryAccepted>`, the same pause mechanism as checkpoint 1, so the
  latest checkpoint holds everything a retry needs. The user's Retry calls
  `IPlanningWorkflow.RetryFailedRunAsync`, which restores the latest checkpoint and answers the
  offer; `RunFailure` re-sends the failed step's input with a fresh repair budget. For the map
  step that input is only the failed chunk positions, so analysed chunks are never analysed
  again. After an unexpected exception the latest checkpoint is the one before the failing
  superstep, so the same method simply re-runs that superstep. A run whose checkpoint was made
  by another workflow topology cannot be retried ("start a new run").
- **Progress and warnings.** Executors emit a library `PlanningProgressEvent` and, when a step
  had failed external tool calls, one `PlanningWarningEvent` (both MAF `WorkflowEvent`s); the
  facade maps MAF events to library contract records (`PlanningUpdate`), so the Application
  layer never sees MAF types.

## Alternatives considered

- **LLM supervisor / group chat / handoff orchestration**: flexible, but the order is fixed
  here; a supervisor adds cost, non-determinism and a new failure mode (skipped steps).
- **One executor that loops over all chunks internally**: simpler graph, but one superstep for
  the whole map, so no checkpoint until it ends and a restart loses everything.
- **LLM assigns, C# only checks**: the original idea; every rejection needs another LLM round,
  results differ between runs, and FR-3 cannot be promised.
- **Optimal solver (integer programming)**: better packing, but a new package and results a
  newcomer cannot follow. The greedy rule is explainable; the user can pin to improve it.
- **Auto-apply accepted suggestions**: fewer clicks, but the plan would depend on LLM output.

## Consequences

- Positive: every number in a plan comes from C# and is unit-tested; the run resumes after a
  restart or at checkpoint 1, and a failed run can be retried from its latest checkpoint; the
  graph is the documentation of the pipeline.
- Negative: the greedy allocator is not optimal and can leave a task unassigned that a smarter
  packing would fit (the matcher can suggest a pin). Every What-If change costs two more LLM
  calls (explainer and reviewer), though the numbers never wait for them. A checkpoint can be
  resumed only by a workflow with the same topology and executor IDs, so K is stored with the
  run and agent IDs are the stable `AgentNames` constants
  ([MAF checkpoints](https://learn.microsoft.com/agent-framework/workflows/checkpoints)).
- Follow-ups, before Day 4:
  - MAF spike: confirm the exact .NET names used here (fan-in edge method, JSON checkpoint
    store type, `ResumeStreamingAsync` signature).
  - Spike: a `RequestPort` pause survives a JSON checkpoint (save, restore in a new workflow
    instance, the request is re-emitted and can be answered).
- Enforcement: unit tests for `CapacityAllocator` (every FR-12 boundary, split rule,
  determinism with shuffled input), `AllocationCommentaryVerifier`, verifiers and the
  workflow with a fake `IChatClient` (including a retry that analyses only the failed chunks);
  a test that the Resource Matcher's output type has no
  field that can set an assignment; review checklist.
