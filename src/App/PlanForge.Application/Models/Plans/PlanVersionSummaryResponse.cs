using PlanForge.Application.Contracts.Models.Planning;
using PlanForge.Application.Models.WhatIf;
using PlanForge.Domain.Planning;

namespace PlanForge.Application.Models.Plans;

/// <summary>
/// One line of the version history: what made the version and when. <paramref name="IsCurrent"/> is true for the latest
/// version only. At most one of <paramref name="EstimateChange"/>, <paramref name="PinChangeCount"/> (above 0) and
/// <paramref name="RestoredFromVersionNumber"/> says what changed.
/// </summary>
public sealed record PlanVersionSummaryResponse(
    Guid VersionId,
    int Number,
    DateTimeOffset CreatedAt,
    PlanVersionOrigin Origin,
    bool IsCurrent,
    int? BasedOnVersionNumber,
    int? RestoredFromVersionNumber,
    EstimateChangeResponse? EstimateChange,
    int PinChangeCount,
    string? AppliedSuggestionId,
    IReadOnlyList<WhatIfChangeSummary> WhatIfChanges,
    PlanningScopeResponse Scope);
