using PlanForge.Agents.Abstractions.ExternalTools;
using PlanForge.Agents.Abstractions.Matching;

namespace PlanForge.Agents.Abstractions.Risk;

/// <summary>The explanation of one finding, and for an unassignable task the recommendation.</summary>
/// <param name="FindingId">The finding explained.</param>
/// <param name="Text">The explanation, written by the model. It contains no number other than a known id.</param>
/// <param name="Recommendation">Hire or Upskill; set only for an unassignable task that is not pin-caused.</param>
/// <param name="UpskillMemberId">The member to upskill, one of the finding's candidates; set only when <paramref name="Recommendation"/> is Upskill.</param>
public sealed record RiskNarrative(string FindingId, string Text, RecommendationKind? Recommendation, MemberId? UpskillMemberId)
{
    /// <summary>Pages of an external source the model cited and a tool of the same agent step returned. Empty when none.</summary>
    public IReadOnlyList<ExternalReference> ExternalReferences { get; init; } = [];
}
