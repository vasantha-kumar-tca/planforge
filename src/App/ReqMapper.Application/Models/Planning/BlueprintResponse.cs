using ReqMapper.Application.Models.BlueprintDiscussion;

namespace ReqMapper.Application.Models.Planning;

/// <summary>
/// The technology blueprint of a run. <paramref name="Status"/> is <c>AwaitingBlueprintReview</c> until the user
/// approved, then <c>BlueprintApproved</c>. Choices come in the order the review shows them.
/// <paramref name="ExternalTools"/> says what the Solution Architect did with external tools, or is null when the
/// blueprint was stored before that was recorded or no tools were involved. <paramref name="CitedPages"/> lists each
/// cited page once. <paramref name="DiscussionLimits"/> is null unless the run awaits the blueprint review.
/// </summary>
public sealed record BlueprintResponse(
    Guid RunId,
    string Status,
    DateTimeOffset? ApprovedAt,
    IReadOnlyList<BlueprintChoiceResponse> Choices,
    ExternalToolUsageResponse? ExternalTools,
    IReadOnlyList<ExternalReferenceResponse> CitedPages,
    BlueprintDiscussionLimitsResponse? DiscussionLimits);

public sealed record BlueprintChoiceResponse(
    string Layer,
    string Technology,
    string SkillName,
    string Origin,
    int PoolHolderCount,
    bool PotentialGap,
    string Rationale,
    IReadOnlyList<BlueprintEvidenceResponse> Evidence,
    ReplacedChoiceResponse? Replaces,
    IReadOnlyList<ExternalReferenceResponse> References);

/// <summary>A verified quote behind a choice. <paramref name="Location"/> reads like "Page 2" or "Lines 4-9".</summary>
public sealed record BlueprintEvidenceResponse(string EvidenceId, string Quote, string DocumentName, string Location);

/// <summary>The choice that a swap by the user replaced.</summary>
public sealed record ReplacedChoiceResponse(string Technology, string Origin, bool MandatedSwapConfirmed);
