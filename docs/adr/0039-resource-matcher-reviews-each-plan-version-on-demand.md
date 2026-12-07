# 0039. The Resource Matcher reviews each plan version on demand, outside the planning workflow

- **Status**: Accepted (2026-12-02)
- **Date**: 2026-12-02
- **Extends**: [ADR 0014](0014-deterministic-planning-workflow-with-csharp-allocation.md), [ADR 0023](0023-application-calls-on-demand-library-facades.md)

## Context

The Resource Matcher explains the C# allocation and suggests pins (changes C# then checks). The
[agentic architecture plan](../plans/agentic-architecture.md) (§4.1, §4.4) puts it in the planning
workflow, after `CapacityAllocator`, with its own retry edge, and plans a separate replan workflow
(Day 7) so that later versions get commentary too.

Day 5a ([plan](../plans/day5a-tasks-allocator.md)) shipped plan versions that do not come from the
workflow: an estimate edit recomputes the allocation in Application through the pure
`IPlanAllocator`, with no model call. Day 5b adds two more such edits: pinning a task and applying a
suggestion. Backlog 5b requires that **every** plan version gets commentary or a clear
"unavailable" state, and that the LLM never blocks the plan.

If the matcher lived only in the workflow, version 1 would have commentary and versions 2+ would
not until Day 7. Putting it in the workflow also bumps `PlanningTopology.Version` once more, so runs
paused or failed under the previous topology could no longer resume or retry.

## Decision

1. We expose the Resource Matcher as an on-demand facade, `IAllocationReviewer`, in
   `ReqMapper.Agents.Abstractions/Allocation/`, following ADR 0023: Application calls it inside the
   request and maps its outcome enum to a `Result` (503 with a `code` when unavailable).
2. The facade runs the agent with the `check_allocation_adjustment` tool, then the C#
   `AllocationCommentaryVerifier` and `AllocationSuggestionChecker`. It returns only verified
   explanations and C#-checked suggestions. The LLM is never asked again for a rejected suggestion.
3. Commentary is **requested automatically and stored once per version**: the plan view asks for
   it (`POST .../plan-versions/{id}/commentary`) when a version has none. The first verified review is
   saved beside the version (a nullable column written once); later calls return it. A failure is
   not stored, so the next request tries again.
4. The matcher adds no workflow step and no topology bump. (The plan hierarchy, ADR 0040, moves
   `PlanningTopology.Version` to 4 for its own reasons.) Every version, including version 1 of a
   run, gets commentary the first time it is viewed.

## Alternatives considered

- **Matcher as a workflow executor (the original plan).** Only version 1 gets commentary until the
  Day 7 replan workflow exists; topology 4 strands topology-3 runs; the plan is saved only after an
  LLM step, so a slow model delays "Plan ready". Not chosen.
- **Commentary inside the pin, apply and estimate requests.** Every edit would wait for an LLM call
  before the user sees the new numbers, against the rule that C# numbers come first. Not chosen.
- **A background job and SSE for commentary.** Correct but adds a job type, a queue and a stream for
  a single call of a few seconds; ADR 0023 rejected the same trade-off for alias suggestions.

## Consequences

- Positive: one path gives commentary to every version (run, estimate edit, pin, suggestion). The
  plan appears without waiting for a model. The matcher strands no paused or failed run.
- Positive: the Day 7 replan workflow can call the same verifier and checker (or the facade) instead
  of a second implementation.
- Negative: the commentary request holds an HTTP request open for one LLM call, bounded by the
  ADR 0010 resilience timeout. Two tabs opening the same version can both call the model; only the
  first result is stored.
- Negative: plan §4.1 and §4.4 of the architecture plan no longer describe where the matcher runs;
  the 5b plan records the departure and docs-sync updates `docs/architecture.md`.
- Enforcement: `DependencyRuleTests` keep Application on Abstractions only; Agents tests (fake
  `IChatClient`) cover the verifier and checker; an Application test proves a failed review stores
  nothing and leaves the version readable. devex-engineer adds `IAllocationReviewer` to the facade
  list in `.claude/rules/architecture.md` and `agent-framework.md`.

## Amendment (2026-12-03): streamed explanation text

The commentary POST stays request/response. The explanations being written stream on `GET .../plan-versions/{id}/commentary/events` (SSE, nothing stored, the client closes it when the POST settles). Suggestions appear only in the POST response, after the C# checker. Streamed text is a draft: the verified explanations replace it, and an error clears it. This narrows the "no SSE for commentary" alternative to text only; the review still adds no job and no queue. The user approved this amendment instead of a new ADR. Plan: [agent-text-streaming](../plans/agent-text-streaming.md).
