namespace ReqMapper.Agents.Abstractions.Risk;

/// <summary>A verified review of the findings of one plan version.</summary>
/// <param name="Narratives">At most one narrative per finding. A finding with none shows without text.</param>
public sealed record RiskReview(IReadOnlyList<RiskNarrative> Narratives);
