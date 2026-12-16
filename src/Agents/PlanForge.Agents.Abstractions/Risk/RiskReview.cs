using PlanForge.Agents.Abstractions.ExternalTools;

namespace PlanForge.Agents.Abstractions.Risk;

/// <summary>A verified review of the findings of one plan version.</summary>
/// <param name="Narratives">At most one narrative per finding. A finding with none shows without text.</param>
public sealed record RiskReview(IReadOnlyList<RiskNarrative> Narratives)
{
    /// <summary>What the external tools did while the review was made. <see langword="null"/> when the agent had none, and for reviews stored before this was recorded.</summary>
    public ExternalToolUsage? ExternalTools { get; init; }
}
