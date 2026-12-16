using PlanForge.Agents.Abstractions.Allocation;
using PlanForge.Agents.Abstractions.Planning;

namespace PlanForge.Agents.Abstractions.Risk;

/// <summary>What <see cref="IRiskReviewer"/> reviews: the findings of one plan version. Members appear by id only, never by name.</summary>
/// <param name="Epics">The epics of the plan.</param>
/// <param name="Stories">The stories of the plan.</param>
/// <param name="Input">What the allocator was given.</param>
/// <param name="Findings">What <see cref="IPlanRiskAnalyzer"/> found.</param>
public sealed record RiskReviewRequest(
    IReadOnlyList<PlanEpic> Epics,
    IReadOnlyList<PlanStory> Stories,
    AllocationRequest Input,
    RiskFindings Findings);
