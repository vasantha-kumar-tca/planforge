namespace PlanForge.Agents.Abstractions.Allocation;

/// <summary>The result of <see cref="IAllocationReviewer.ReviewAsync"/>.</summary>
/// <param name="Outcome">How the review ended.</param>
/// <param name="Review">The verified review. Set only when <paramref name="Outcome"/> is <see cref="AllocationReviewOutcome.Completed"/>.</param>
public sealed record AllocationReviewResult(AllocationReviewOutcome Outcome, AllocationReview? Review);
