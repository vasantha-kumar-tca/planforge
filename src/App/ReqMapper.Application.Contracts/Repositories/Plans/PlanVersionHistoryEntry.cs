using ReqMapper.Domain.Planning;

namespace ReqMapper.Application.Contracts.Repositories.Plans;

/// <summary>
/// One line of a project's version history: only what the list shows, never the plan content, commentary or risk review.
/// The origin is worked out by the Domain rule from the same fields a <see cref="PlanVersion"/> keeps.
/// </summary>
public sealed record PlanVersionHistoryEntry(
    PlanVersionId Id,
    PlanningRunId RunId,
    int Number,
    DateTimeOffset CreatedAt,
    PlanVersionId? BasedOnVersionId,
    RestoredFrom? RestoredFrom,
    EstimateChange? EstimateChange,
    int PinChangeCount,
    string? AppliedSuggestionId,
    IReadOnlyList<WhatIfChange> WhatIfChanges)
{
    public PlanVersionOrigin Origin =>
        PlanVersionOriginRule.Of(
            RestoredFrom, AppliedSuggestionId, PinChangeCount > 0, EstimateChange is not null, WhatIfChanges.Count > 0);
}
