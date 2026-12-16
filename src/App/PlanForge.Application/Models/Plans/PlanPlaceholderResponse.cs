namespace PlanForge.Application.Models.Plans;

/// <summary>A placeholder person a What-If change added to the plan: not a pool member, only in this plan and its later versions.</summary>
public sealed record PlanPlaceholderResponse(Guid MemberId, string Label, decimal WeeklyCapacity, IReadOnlyList<string> Skills);
