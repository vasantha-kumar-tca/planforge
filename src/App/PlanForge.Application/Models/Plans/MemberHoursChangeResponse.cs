namespace PlanForge.Application.Models.Plans;

/// <summary>How a suggestion changes one person's assigned hours.</summary>
public sealed record MemberHoursChangeResponse(Guid MemberId, string? MemberName, decimal FromHours, decimal ToHours);
