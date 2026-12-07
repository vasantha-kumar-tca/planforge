# 0043. A linear plan version history, where restore saves a frozen copy and no replan workflow exists

- **Status**: Accepted (2026-12-07)
- **Date**: 2026-12-07
- **Extends**: [ADR 0039](0039-resource-matcher-reviews-each-plan-version-on-demand.md) and
  [ADR 0042](0042-gap-risk-findings-on-read-and-reviewer-facade.md) (not superseded).
- **Supersedes in part**: [ADR 0014](0014-deterministic-planning-workflow-with-csharp-allocation.md),
  the sentence in "Checkpoint 2 is application state" that plans a **replan workflow**
  (allocator, matcher, risk analyzer, reviewer) for What-If changes and estimate edits, and the
  automatic refresh of explanations after a change. The rest of ADR 0014 stands.

## Context

FR-15 asks for plan versions the user can list, compare and undo. Versions already exist: the
planning run saves version 1, and every estimate edit, pin change and applied suggestion saves
the next version through
[NextPlanVersionWriter](../../src/App/ReqMapper.Application/Helpers/Plans/NextPlanVersionWriter.cs),
which re-runs the pure `IPlanAllocator` against the pool and policy frozen in
[PlanContent](../../src/App/ReqMapper.Application.Contracts/Models/Plans/PlanContent.cs). A version
never changes once saved.

Two questions are open. First, what "undo" means: the user decided it creates a new version whose
content equals the chosen earlier one, history stays linear and nothing is deleted. That leaves
the question of which inputs the copy uses when the team has changed since: a person removed from
the Resource Pool, or a new weekly capacity. Second, ADR 0014 planned a replan workflow for every
change. Since then ADR 0039 made the Resource Matcher review on demand per version, ADR 0042
computes findings on read and explains them on demand, and edits reallocate in Application with no
model call. Nothing is left for a replan workflow to do.

## Decision

- **History is linear.** A version has one predecessor (`BasedOnVersionId`, always the version
  just before it). Only the newest version, the *current* one, can be changed; every change makes
  the next number. Versions are never deleted one by one, and there are no branches.
- **Restore saves a frozen copy.** Restoring version N saves a new current version whose content
  is version N's stored `PlanContent`, copied as it is: tasks, allocation, pins, the pool as it was,
  the allocation policy and the risk thresholds. The allocator does not run again. The new version
  records `RestoredFrom` (id and number of version N). Its findings are worked out on read and its
  explanations and suggestions are written on demand, like any new version; neither is copied.
- **The origin of a version is derived in the Domain.** `PlanVersion.Origin` (`PlanningRun`,
  `EstimateEdit`, `PinChange`, `AppliedSuggestion`, `Restore`) follows from the fields the version
  already stores. Day 7b adds one value and one factory method for an applied What-If change.
- **No replan workflow.** A change that makes a new version is an Application use case that calls
  `NextPlanVersionWriter`. The planning workflow keeps topology 4. The What-If chat (Day 7b) turns
  a sentence into structured changes through the `IWhatIfParser` facade and then saves them
  through the same writer. `IReplanningService`, named in the agentic architecture plan, is not built.

## Alternatives considered

- **Re-allocate the restored tasks against today's Resource Pool.** It reflects the team as it is
  now. We did not choose it: the result is no longer "the plan of version N", so undo would not
  undo; it can fail or leave tasks unassigned when people left; and it contradicts `PlanContent`,
  which freezes the pool so that every recomputation uses the same inputs. Planning against today's
  team stays the job of a new planning run.
- **Move a "current" pointer back to version N (no new version).** Cheaper, but the history would
  stop telling the truth about what happened and in which order, and an edit after an undo would
  create a branch.
- **Keep ADR 0014's replan workflow.** It would add a MAF graph whose only C# step (the allocator)
  already runs in the request, and whose LLM steps ADRs 0039 and 0042 moved to on-demand calls.

## Consequences

- Positive: undo is exact and instant (no model, no allocator); the history reads like a log;
  Day 7b plugs into the existing writer.
- Positive: one new nullable `jsonb` column (`RestoredFrom`) and no change to `PlanContent`.
- Negative: a restored version may name people who have left (shown as "Former member") and keeps
  their old capacity. Later edits of it recompute against that same frozen pool, as edits of any
  version do today.
- Negative: a restored version has no explanations until asked, even though the copied version
  may have had them.
- Enforcement: Domain tests for `CreateRestoredFrom` and `Origin`; an Application test that the
  restored content equals the source content and that the allocator is not called; review.
