# Plan: Gaps and risks on the plan (Day 6)

## 1. Goal

A delivery manager opens the Plan tab and sees where the team cannot deliver on the version shown:
- tasks nobody can take, with Hire or Upskill
- people at or over the overload threshold
- skills held by one person
- tasks that block many others

C# finds and measures every item and lists the upskill candidates for each unassignable task. The
Gap & Risk Reviewer (AI) explains the items and chooses Hire or Upskill; C# verifies that choice.
This covers AC1–AC7; the map is in §6. Decisions are in
[ADR 0042](../adr/0042-gap-risk-findings-on-read-and-reviewer-facade.md). The UX spec is
[plan-hierarchy, Day 6](../ux/plan-hierarchy.md#day-6-gaps-and-risks).

## 2. Design

- **Agents.Abstractions `Risk/`**: the contracts in §3.
- **Agents**:
  - `Risk/PlanRiskAnalyzer` holds the rules below. It uses `SkillMatcher`, which gains
    `GroupKey(skillKey)`.
  - `Risk/RiskReviewVerifier` checks the model output, including each Hire or Upskill choice
    against the task's candidate list.
  - `Risk/RiskReviewer` is the facade. Its step is `Agents/GapRiskReviewer/` (`RiskReviewProposal`,
    `GapRiskReviewerStep`), with the prompt `Prompts/GapRiskReviewer.md`. It calls no tools (MCP is
    Day 8).
  - `Agents/ReviewTextRule` is extracted from `AllocationCommentaryVerifier.IsAcceptableText` and
    shared by both verifiers.
  - Registered in `AddReqMapperAgents`.
- **Domain**: `PlanningRunStage.ReviewingRisks`, after `AllocatingCapacity`.
- **Contracts**: `PlanContent.RiskPolicy` (new `init`; null for old JSON, which falls back to the
  configured policy), `StoredPlanVersion.RiskReview?`,
  `IPlanVersionRepository.Add(version, content, RiskReview? riskReview)`, `TrySetRiskReviewAsync`.
- **Application**:
  - A review step in `RunPlanningJobHandler`.
  - `Services/Plans/ReviewPlanRisksHandler`, the same shape as `ReviewPlanVersionHandler`.
  - `Helpers/Plans/PlanRisksBuilder`: the DTO, names, titles, `utilisationPercent` through
    `UtilisationPercentage.Of`, and `nearestMember` (the stored Upskill member joined to the
    read-time candidate list for proficiency and free hours).
  - `PlanVersionPresenter` runs the analyzer and adds `Risks`, reusing the commentary handler's
    `PlanContent` → `AllocationRequest` mapping (extract if private).
  - `NextPlanVersionWriter` carries `RiskPolicy` forward; three new `PlanVersionErrors`.
- **Infrastructure**:
  - `PlanningPolicyOptions` and its validator gain `OverloadThresholdPercent` (95, validated
    0 < x ≤ 100) and `BottleneckMinimumDependants` (3, validated ≥ 1).
  - `AddPlanningPolicy()` registers a `RiskPolicy` singleton.
  - Column `PlanVersions.RiskReview jsonb null`, migration `AddPlanRiskReview`.
  - `TrySetRiskReviewAsync` is a conditional, owner-filtered update.
- **Api**: one endpoint in `PlanVersionEndpoints`.
- **Web**: `plan-risks.store.ts`, dumb `risk-summary-strip` and `risk-findings-list`, page
  wiring, the People row anchor, the run stage label.

**Patterns.** Reused: the facade with an outcome enum (ADR 0023) and the write-once review column
(ADR 0039). No workflow executor, so the topology stays at 4.

**Analyzer rules** (`AvailableHours` is `MemberLoad.AvailableHours`, after the capacity ceiling,
the same base as the People table; holder counts are alias-aware):

- **Unassignable**: every `UnassignedTask`.
  - For `NoQualifiedMember` and `InsufficientCapacity`, C# lists the `UpskillCandidates`: members
    who hold the skill or an alias below the required level, with free hours (available minus
    assigned) at least the estimate. Order: highest proficiency, most free hours, lowest member
    ID. The list may be empty.
  - The reviewer, not C#, chooses Hire or Upskill (§3 lists what the verifier accepts).
  - Pin-caused reasons get an empty list and no recommendation; the UI shows the pin reason.
- **Overloaded**: available > 0 and assigned / available × 100 ≥ `OverloadThresholdPercent`.
- **Bus factor**: tasks with exactly one holder at the task's minimum level, grouped by (skill
  group, member).
- **Bottleneck**: an *assigned* task with ≥ `BottleneckMinimumDependants` direct dependants (tasks
  whose `DependsOn` holds it), when either holds:
  - one qualified holder (`SingleQualifiedMember`)
  - any assignee is overloaded (`OverloadedAssignee`)
- **IDs** are `R1..Rn` in a fixed order:
  1. unassignable, by task order
  2. overloaded, by pool order
  3. bus factor, by skill key then pool order
  4. bottleneck, by task order

## 3. Contracts

```csharp
// Agents.Abstractions/Risk (XML docs on every public member)
public sealed record RiskPolicy(decimal OverloadThresholdPercent, int BottleneckMinimumDependants);
public sealed record RiskAnalysisRequest(AllocationRequest Input, AllocationResult Allocation, RiskPolicy Policy);
public interface IPlanRiskAnalyzer { RiskFindings Analyse(RiskAnalysisRequest request); } // throws ArgumentException
public sealed record RiskFindings(IReadOnlyList<UnassignableTaskFinding> Unassignable,
    IReadOnlyList<OverloadFinding> Overloaded, IReadOnlyList<BusFactorFinding> BusFactor,
    IReadOnlyList<BottleneckFinding> Bottlenecks) { public bool IsEmpty { get; } }
public enum RecommendationKind { Hire, Upskill }
public sealed record UpskillCandidate(MemberId MemberId, int CurrentProficiency, decimal FreeHours);
public sealed record UnassignableTaskFinding(string FindingId, string TaskId, UnassignedReason Reason,
    IReadOnlyList<UpskillCandidate> UpskillCandidates); // ordered; empty for pin reasons
public sealed record OverloadFinding(string FindingId, MemberId MemberId, decimal AssignedHours, decimal AvailableHours);
public sealed record BusFactorFinding(string FindingId, string SkillKey, MemberId MemberId, IReadOnlyList<string> TaskIds);
public enum BottleneckCause { SingleQualifiedMember, OverloadedAssignee }
public sealed record BottleneckFinding(string FindingId, string TaskId, IReadOnlyList<string> DependantTaskIds,
    BottleneckCause Cause, IReadOnlyList<MemberId> MemberIds);

public interface IRiskReviewer { Task<RiskReviewResult> ReviewAsync(RiskReviewRequest request,
    IAgentTextSink? textSink, CancellationToken cancellationToken); }
public sealed record RiskReviewRequest(IReadOnlyList<PlanEpic> Epics, IReadOnlyList<PlanStory> Stories,
    AllocationRequest Input, RiskFindings Findings);          // member IDs only, never names
public enum RiskReviewOutcome { Completed, LlmNotConfigured, LlmUnavailable, InvalidModelResponse }
public sealed record RiskReviewResult(RiskReviewOutcome Outcome, RiskReview? Review);
public sealed record RiskReview(IReadOnlyList<RiskNarrative> Narratives);
public sealed record RiskNarrative(string FindingId, string Text,
    RecommendationKind? Recommendation, MemberId? UpskillMemberId); // both null except on unassignable
```

`UpskillCandidates` stay internal (not in the DTO); the builder joins the stored Upskill member to
them for `nearestMember`.

**Reviewer outcomes.**
- No findings: `Completed` with an empty review and no model call.
- No chat client: `LlmNotConfigured`.
- An exception: `LlmUnavailable`.
- The verifier keeps the first narrative per known finding ID that passes `ReviewTextRule` (≤ 400
  characters; no number unless it is a known task, story, epic, finding or candidate member ID). It
  drops the rest and logs the count.
- Recommendation rules. The verifier also drops an item when:
  - the finding ID or task ID is unknown;
  - it carries a recommendation for a finding that is not unassignable, or is pin-caused;
  - it is an unassignable, non-pin item with no recommendation;
  - it is `Upskill` with no member, a member not in that finding's `UpskillCandidates`, or an
    empty list; or `Hire` with a member.
- One repair round runs through `AgentStepRunner`. If nothing survives, the outcome is
  `InvalidModelResponse`.

**Repository.** `Task<bool> TrySetRiskReviewAsync(PlanVersionId id, RiskReview review, CancellationToken ct)`.

**Endpoint.** `POST /api/projects/{projectId}/plan-versions/{versionId}/risk-review` takes no
body and is idempotent.
- `200 PlanRisksResponse`: a stored review is returned as is, and a lost race reads the stored one.
- `404 Plans.VersionNotFound`.
- `503` with a `code` of `Plans.RiskReviewLlmNotConfigured`, `Plans.RiskReviewLlmUnavailable` or
  `Plans.RiskReviewInvalid`.

**DTO** `PlanRisksResponse` (also `PlanVersionResponse.Risks`, never filtered):

```
{ versionId, reviewStatus: "NotRequested"|"Ready",
  policy { overloadThresholdPercent: decimal, bottleneckMinimumDependants: int },
  summary { unassignableCount, overloadedCount, busFactorCount, bottleneckCount: int },
  unassignable[] { findingId, taskId, taskTitle, skillName, minimumProficiency, unassignedReason,
    recommendation: "Hire"|"Upskill"|null,   // stored review; null = "No recommendation yet" or pin
    nearestMember { memberId, memberName|null, currentProficiency, freeHours } | null, narrative|null },
  overloaded[] { findingId, memberId, memberName|null, assignedHours, availableHours,
    utilisationPercent: decimal|null, narrative|null },
  busFactor[] { findingId, skillName, memberId, memberName|null, tasks[] { taskId, taskTitle }, narrative|null },
  bottlenecks[] { findingId, taskId, taskTitle, dependantCount, dependantTaskIds[], cause,
    members[] { memberId, memberName|null }, narrative|null } }
```

- `reviewStatus` is `Ready` when a review is stored or when there are no findings.
- `recommendation` and `nearestMember` come from the stored review. `nearestMember` is set only
  for Upskill. With no stored review, or a dropped item, both are null.
- `skillName` is the task's `SkillName`; for bus factor it comes from the first task.
- The Angular interfaces in the plan models mirror this exactly.
- `PlanRunStage` adds `'ReviewingRisks'`.

## 4. Flow

**Planning run.**
1. The workflow yields the `PlanProposal`.
2. The handler sets `content = PlanContent.From(proposal) with { RiskPolicy = policy }` and runs
   `Analyse`.
3. It publishes stage `ReviewingRisks`.
4. It calls `ReviewAsync` with the run text sink. The draft is published as `AgentTextWritten`
   (agent `GapRiskReviewer`).
5. On `Completed` it keeps the review.
6. `CompleteAsync` runs `plans.Add(version, content, review)` and then `SaveFinishedRunAsync`, in
   one transaction as today.

*Failure:* any other outcome at step 5 logs a warning and saves version 1 with no review. The run
still completes (AC5); unassignable findings show with no recommendation. Cancellation propagates.

**Estimate edit (AC7).**
1. `NextPlanVersionWriter` saves N+1 with `RiskReview` null.
2. Its findings are computed on read (`NotRequested`), with no recommendations yet.
3. `PlanRisksStore` POSTs once for N+1.
4. The region shows "Writing explanations…" until it gets `200` (recommendations appear with the
   text), or the unavailable notice on `503`.

## 5. UX

Full spec: [plan-hierarchy.md, Day 6](../ux/plan-hierarchy.md#day-6-gaps-and-risks) (D6.1–D6.7).

A "Gaps and risks" region above Suggestions (a 48 px row opening a sheet below 600 px): summary
strip and four groups. No new tokens; states, keyboard order and copy are in the spec.

## 6. Tests

- **Agents**: analyzer boundaries (95 % overloaded, 94.9 % not; available 0 not; 3 dependants yes,
  2 no); alias holders; candidate list and tie-breaks; empty list when no one has the hours; pin
  reasons get an empty list; stable `R` order; invalid request throws. Verifier: unknown IDs,
  duplicates, digits, blank or long text, recommendation on a non-unassignable or pin finding,
  missing recommendation, Hire with a member: all dropped. Fake LLM (scripted):
  valid Hire kept; valid Upskill kept with its member; Upskill naming a non-candidate or with an
  empty candidate list dropped; reviewer failure (no recommendation, outcome error); no client;
  garbage then repair; no call for empty findings; no member names in the prompt.
- **Domain**: stage order.
- **Application**: the run stores the review with version 1; each failure outcome still completes
  the run; stage and draft published. Handler: stored review, outcome → error, lost race.
  Builder: removed member, null percent, `reviewStatus`, `nearestMember` joined from candidates,
  no recommendation without a review. An edit over the threshold lists the
  person in N+1.
- **Infrastructure**: options validation (0, 100.1, 0 dependants rejected); repository round trip
  and conditional update (recommendation stored); old content without `RiskPolicy`.
- **Api**: 200, 404, each 503 code; `risks` on `GET latest`.
- **Web**: store (one POST per version, none when Ready, 503 mapping, retry); components (every
  D6.5 state, "No recommendation yet", buttons emit); page wiring; run stage label.

| AC | Work | Test |
|---|---|---|
| AC1 | Analyzer candidates, reviewer choice, verifier, builder, list | scripted fake-LLM Hire and Upskill tests; candidate tests; list spec |
| AC2 | Bus-factor rule | analyzer test; list spec |
| AC3 | Overload rule with hours | boundary test; builder hours |
| AC4 | Bottleneck rule | threshold and cause tests |
| AC5 | Verifier, run handler, notice | hostile output; failure outcomes (no recommendation); store 503 |
| AC6 | Empty state | builder `Ready` when empty; list empty spec |
| AC7 | Read-time analysis, background POST | edit integration test; store per-version POST |

## 7. Work breakdown

One brief, steps in order; each ships its tests.

1. [developer · add-agent-tool, add-maf-agent, write-agent-prompt, test-agents-with-fake-llm]
   `Risk/` contracts, analyzer, `SkillMatcher.GroupKey`, `ReviewTextRule`, verifier, step,
   prompt, facade, DI.
2. [developer · add-domain-model, add-persistence] `ReviewingRisks`, `PlanContent.RiskPolicy`,
   `StoredPlanVersion.RiskReview`, `Add` change, column, migration, `TrySetRiskReviewAsync`,
   options, validator, `RiskPolicy` registration.
3. [developer · add-use-case, add-api-endpoint] run-handler step, `ReviewPlanRisksHandler`,
   errors, `PlanRisksBuilder`, presenter `Risks`, writer carries the policy, endpoint.
4. [developer · add-signal-store, build-ui-component, add-angular-feature] models, API method,
   `PlanRisksStore`, two components, page wiring, People row anchor, run stage label (can start
   in parallel from §3 and the UX spec).
5. [developer · update-codebase-tour] `docs/architecture.md`, the tour (`Risk/`), the blueprint
   Day 6 status. The ADR index row exists.

## 8. Risks and open questions

- **Decided (user)**: the model picks Hire/Upskill, C# verifies (ADR 0042). Pin-caused unassigned
  tasks get only the pin reason. Overlaps are allowed (see §2). Open: none.
- **Risk**: one more model call per run; a failure drops the text and recommendations.
- **Risk**: stored narratives point at `R` IDs; content and policy are frozen per version. A
  future rule change must clear `RiskReview` in its migration.
- **Demo**: the choice depends on the model, so sample data must make it obvious: a skill no one
  holds (Hire), a skill held below the level by a member with free hours (Upskill), a sole holder
  (bus factor). Step 1 checks this with create-test-data-builders.

## 9. ADRs written

- [docs/adr/0042-gap-risk-findings-on-read-and-reviewer-facade.md](../adr/0042-gap-risk-findings-on-read-and-reviewer-facade.md) (Proposed)
