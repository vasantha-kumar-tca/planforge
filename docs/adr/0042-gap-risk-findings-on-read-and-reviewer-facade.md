# 0042. Gap and risk findings are computed on read; the Gap & Risk Reviewer is a facade

- **Status**: Accepted
- **Date**: 2026-12-07
- **Extends**: [ADR 0039](0039-resource-matcher-reviews-each-plan-version-on-demand.md),
  [ADR 0014](0014-deterministic-planning-workflow-with-csharp-allocation.md)

## Context

FR-13 asks for skill gaps and staffing risks on every plan version: unassignable tasks,
overloaded people, bus-factor risks and dependency bottlenecks, each with a short explanation and,
for unassignable tasks, a hire-or-upskill recommendation. The user decided that the reviewer runs
as the last step of each planning run, that an estimate edit or pin updates the findings at once,
and that the explanations then refresh in the background like the allocation commentary.

The agentic plan ([§4.1](../plans/agentic-architecture.md)) sketched the reviewer as a workflow
executor after allocation. Adding an executor bumps the workflow topology (version 4 today), so
runs paused under the old topology could not resume, and it would not help version edits, which
never run the workflow. The findings themselves are arithmetic over the stored allocation: they
must be exact and must never depend on a model.

## Decision

- **Findings are deterministic and computed on read.** A pure library facade
  `IPlanRiskAnalyzer.Analyse(RiskAnalysisRequest)` (Abstractions `Risk/`, implemented in
  `PlanForge.Agents/Risk/`) returns `RiskFindings` from the allocation input, the allocation result
  and a `RiskPolicy`. Like `IPlanAllocator` it is model-free and throws `ArgumentException` on an
  invalid request. Findings are never stored; the plan version presenter computes them each read,
  so every new version (estimate edit, pin, applied suggestion) has fresh findings with no extra
  write.
- **Two thresholds are planning policy**: `PlanningPolicy:OverloadThresholdPercent` (default 95)
  and `PlanningPolicy:BottleneckMinimumDependants` (default 3), validated at startup and frozen per
  version in `PlanContent.RiskPolicy` so an old version reads the same after a config change.
  A version saved before Day 6 has no policy; storing a review freezes the policy it was made
  with, and a stored narrative whose kind does not match its finding is dropped on read.
- **The reviewer chooses Hire or Upskill; C# supplies the candidates and verifies the choice.**
  For each unassignable task (not pin-caused), C# lists the upskill candidates: members who hold
  the skill or an alias below the required level, with their proficiency and free hours. The list
  goes to the reviewer as input. The reviewer picks `Hire` or `Upskill` and writes the reason; for
  Upskill it names a member from that task's list. The verifier drops an item with an unknown
  task, a recommendation on a task that is not unassignable or is pin-caused, an Upskill with no
  member, a member not in the list, or an empty list. With no valid recommendation (reviewer
  failed, item dropped, review not yet done) the finding shows with no recommendation. This is
  golden rule 3: the LLM proposes, C# verifies.
- **The reviewer is an on-demand facade, outside the workflow**:
  `IRiskReviewer.ReviewAsync(RiskReviewRequest, IAgentTextSink?, CancellationToken)` returns an
  outcome enum, like `IAllocationReviewer`. The topology stays at version 4. It is called in two
  places: by `RunPlanningJobHandler` after the workflow yields the proposal (new run stage
  `ReviewingRisks`, saved with version 1 in the same transaction), and by
  `POST .../plan-versions/{versionId}/risk-review` for any version without a stored review.
- **Its text and recommendations are verified and stored once per version** in a nullable
  `RiskReview` jsonb column written by a conditional update, as ADR 0039 does for commentary. Each
  narrative must name a real finding ID and pass the shared review text rule (no number unless it
  is a known ID). Failing items are dropped. When nothing survives, the outcome is `InvalidModelResponse`. A reviewer
  failure never fails the run or the plan: findings show without explanations.

## Alternatives considered

- **A workflow executor (agentic plan §4.1)**: matches the original sketch, but bumps the topology,
  strands paused runs and still needs a second path for version edits. Rejected.
- **Store findings with each version**: saves a computation per read, but adds a write to every
  edit path and can drift from the allocation if the rules change. The analysis is linear in tasks
  and cheap. Rejected.
- **C# chooses Hire or Upskill** (Upskill when a member holds the skill below the level and has
  free hours, else Hire; the model writes only the text): the demo would not depend on the model,
  and AC1 would hold when the model is down. Rejected by the user for a richer judgement, with C#
  still verifying it.

## Consequences

- Positive: findings are exact, tested C#, and always present. No migration of paused runs.
  Version edits get findings for free. One review pattern (facade, verifier, write-once column)
  now serves both reviewers.
- Negative: a planning run takes one more model call, and the run page gains a stage. Findings
  are recomputed on every read. Stored reviews refer to finding IDs (`R1`…) and candidate members,
  so the analyzer's ordering and candidate rules must stay stable for a version's content and
  policy. Recommendations depend on the model: without a stored review they are absent, and the
  demo data must make the choice obvious.
- Enforcement: unit tests pin the finding order and every rule. Verifier tests cover hostile model
  output. Architecture tests keep `Risk/` free of App references. Review checks that no
  threshold is compared in the UI.
