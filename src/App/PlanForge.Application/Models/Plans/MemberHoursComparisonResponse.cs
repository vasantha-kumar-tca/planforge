namespace PlanForge.Application.Models.Plans;

/// <summary>
/// The hours one person is assigned in each of two versions. <paramref name="DifferenceHours"/> is to minus from.
/// The name is null when the member was deleted since (a former member).
/// </summary>
public sealed record MemberHoursComparisonResponse(
    Guid MemberId, string? MemberName, decimal FromAssignedHours, decimal ToAssignedHours, decimal DifferenceHours);
