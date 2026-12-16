namespace PlanForge.Application.Models.Plans;

/// <summary>A member the assignee filter can choose. The name is null when the member was deleted since.</summary>
public sealed record MemberOptionResponse(Guid MemberId, string? MemberName);
