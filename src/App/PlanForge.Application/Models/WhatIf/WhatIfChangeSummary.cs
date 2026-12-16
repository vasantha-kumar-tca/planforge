namespace PlanForge.Application.Models.WhatIf;

/// <summary>One change of a What-If version in the version list, with the person named now (null for a deleted member).</summary>
public sealed record WhatIfChangeSummary(
    string Kind,
    Guid? MemberId,
    string? MemberName,
    string? TaskId,
    decimal? LeaveWeeks,
    decimal? LeaveHours,
    decimal? FromWeeklyHours,
    decimal? ToWeeklyHours,
    string? PlaceholderLabel);
