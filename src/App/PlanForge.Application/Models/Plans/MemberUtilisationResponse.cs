namespace PlanForge.Application.Models.Plans;

/// <summary>
/// How much of a member's available hours the plan uses. <paramref name="UtilisationPercent"/> is null when the
/// member has no available hours, and is rounded to one decimal for display only.
/// </summary>
public sealed record MemberUtilisationResponse(
    Guid MemberId,
    string? MemberName,
    decimal WeeklyCapacity,
    decimal LeaveHours,
    decimal AvailableHours,
    decimal AssignedHours,
    decimal? UtilisationPercent);
