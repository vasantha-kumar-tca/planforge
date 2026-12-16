namespace PlanForge.Domain.Planning;

/// <summary>What made a plan version: the planning run, or one kind of later change.</summary>
public enum PlanVersionOrigin
{
    PlanningRun,
    EstimateEdit,
    PinChange,
    AppliedSuggestion,
    Restore,
    WhatIf,
}
