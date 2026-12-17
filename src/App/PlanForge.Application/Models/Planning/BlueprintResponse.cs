using PlanForge.Application.Models.BlueprintDiscussion;

namespace PlanForge.Application.Models.Planning;

/// <summary>
/// The technology blueprint of a run. <paramref name="Status"/> is <c>AwaitingBlueprintReview</c> until the user
/// approved, then <c>BlueprintApproved</c>. Choices come in the order the review shows them.
/// <paramref name="ExternalTools"/> says what the Solution Architect did with external tools, or is null when the
/// blueprint was stored before that was recorded or no tools were involved. <paramref name="CitedPages"/> lists each
/// cited page once. <paramref name="DiscussionLimits"/> is null unless the run awaits the blueprint review.
/// <paramref name="Architecture"/> is the diagram of the same blueprint the choices come from, and <paramref name="Flows"/> its sequence flows.
/// </summary>
public sealed record BlueprintResponse(
    Guid RunId,
    string Status,
    DateTimeOffset? ApprovedAt,
    IReadOnlyList<BlueprintChoiceResponse> Choices,
    ExternalToolUsageResponse? ExternalTools,
    IReadOnlyList<ExternalReferenceResponse> CitedPages,
    BlueprintDiscussionLimitsResponse? DiscussionLimits,
    ArchitectureViewResponse Architecture,
    FlowsViewResponse Flows);
