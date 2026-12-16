namespace PlanForge.Domain.Planning;

/// <summary>The kinds of staffing change a user can ask for in the What-If chat.</summary>
public enum WhatIfChangeKind
{
    Leave,
    WeeklyCapacity,
    AddMember,
    AddPlaceholder,
    RemoveMember,
    Pin,
    Unpin,
}
