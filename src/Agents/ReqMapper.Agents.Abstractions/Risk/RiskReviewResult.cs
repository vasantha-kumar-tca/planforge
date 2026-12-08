namespace ReqMapper.Agents.Abstractions.Risk;

/// <summary>The result of <see cref="IRiskReviewer.ReviewAsync"/>.</summary>
/// <param name="Outcome">How the review ended.</param>
/// <param name="Review">The verified review. Set only when <paramref name="Outcome"/> is <see cref="RiskReviewOutcome.Completed"/>.</param>
public sealed record RiskReviewResult(RiskReviewOutcome Outcome, RiskReview? Review)
{
    /// <summary>Whether an external tool source was unavailable or failed during the review, so the narratives were written without it.</summary>
    public bool ExternalToolsUnavailable { get; init; }
}
