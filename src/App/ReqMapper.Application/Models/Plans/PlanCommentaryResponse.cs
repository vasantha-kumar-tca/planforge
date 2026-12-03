namespace ReqMapper.Application.Models.Plans;

/// <summary>
/// The matcher's commentary on a whole plan version, never filtered. <paramref name="Status"/> is
/// <see cref="PlanCommentaryStatus.NotRequested"/> until a review is stored, then <see cref="PlanCommentaryStatus.Ready"/>.
/// </summary>
public sealed record PlanCommentaryResponse(
    Guid VersionId,
    string Status,
    IReadOnlyList<CommentaryExplanationResponse> Explanations,
    IReadOnlyList<AllocationSuggestionResponse> Suggestions,
    IReadOnlyList<RejectedSuggestionResponse> Rejected);
