namespace PlanForge.Domain.Planning;

/// <summary>
/// The one rule that says what made a plan version, from the history fields it keeps. A version made by restoring
/// is a restore even if it carries nothing else; an applied suggestion is a kind of pin change, so it is checked first.
/// A What-If version keeps its change set in its own field and has no pin changes.
/// </summary>
public static class PlanVersionOriginRule
{
    public static PlanVersionOrigin Of(
        RestoredFrom? restoredFrom,
        string? appliedSuggestionId,
        bool hasPinChanges,
        bool hasEstimateChange,
        bool hasWhatIfChanges) =>
        restoredFrom is not null ? PlanVersionOrigin.Restore
        : hasWhatIfChanges ? PlanVersionOrigin.WhatIf
        : appliedSuggestionId is not null ? PlanVersionOrigin.AppliedSuggestion
        : hasPinChanges ? PlanVersionOrigin.PinChange
        : hasEstimateChange ? PlanVersionOrigin.EstimateEdit
        : PlanVersionOrigin.PlanningRun;
}
