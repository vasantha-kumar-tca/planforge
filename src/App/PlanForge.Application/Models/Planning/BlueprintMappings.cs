using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Application.Contracts.Models.Planning;
using PlanForge.Application.Helpers.Planning;
using PlanForge.Application.Models.BlueprintDiscussion;
using PlanForge.Domain.Planning;
using PlanningRunId = PlanForge.Domain.Planning.PlanningRunId;

namespace PlanForge.Application.Models.Planning;

/// <summary>Maps a stored blueprint to what the client receives.</summary>
internal static class BlueprintMappings
{
    private const string AwaitingStatus = nameof(PlanningRunStatus.AwaitingBlueprintReview);
    private const string ApprovedStatus = nameof(PlanningRunStatus.BlueprintApproved);

    /// <summary>The approved blueprint once there is one, otherwise the proposed one. The status follows the data, not the run.</summary>
    public static BlueprintResponse ToResponse(
        this StoredBlueprint stored, PlanningRunId runId, BlueprintDiscussionLimitsResponse? discussionLimits)
    {
        TechBlueprint shown = stored.Approved ?? stored.Proposed;

        List<BlueprintChoiceResponse> choices = [.. InReviewOrder(shown.Choices).Select(ToResponse)];

        return new BlueprintResponse(
            runId.Value,
            stored.Approved is null ? AwaitingStatus : ApprovedStatus,
            stored.ApprovedAt,
            choices,
            shown.ExternalTools.ToResponse(),
            choices.Select(choice => choice.References).Distinct(),
            discussionLimits,
            ArchitectureViewBuilder.Build(shown),
            FlowViewBuilder.Build(shown));
    }

    // Mandated first, then Preferred, then the rest; the layer breaks ties, so the order never depends on a database (FR-9).
    private static IEnumerable<TechChoice> InReviewOrder(IReadOnlyList<TechChoice> choices) =>
        choices
            .OrderBy(choice => Rank(choice.Origin))
            .ThenBy(choice => choice.Layer, StringComparer.OrdinalIgnoreCase)
            .ThenBy(choice => choice.Layer, StringComparer.Ordinal);

    private static int Rank(OriginTag origin) => origin switch
    {
        OriginTag.Mandated => 0,
        OriginTag.Preferred => 1,
        _ => 2,
    };

    private static BlueprintChoiceResponse ToResponse(TechChoice choice) => new(
        choice.Layer,
        choice.Technology,
        choice.SkillName,
        choice.Origin.ToString(),
        choice.PoolHolderCount,
        choice.PotentialGap,
        choice.Rationale,
        [.. choice.Evidence.Select(ToResponse)],
        choice.Replaces is null
            ? null
            : new ReplacedChoiceResponse(
                choice.Replaces.Technology, choice.Replaces.Origin.ToString(), choice.Replaces.MandatedSwapConfirmed),
        choice.ExternalReferences.ToResponses());

    public static BlueprintEvidenceResponse ToResponse(this Evidence evidence) => new(
        $"E{evidence.Id.Value}",
        evidence.Quote,
        evidence.Location.DocumentName,
        LocationText(evidence.Location));

    private static string LocationText(SourceLocation location) =>
        location switch
        {
            { PageNumber: { } page } => $"Page {page}",
            { SlideNumber: { } slide } => $"Slide {slide}",
            _ => $"Lines {location.StartLine}-{location.EndLine}",
        };
}
