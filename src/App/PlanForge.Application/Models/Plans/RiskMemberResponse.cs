namespace PlanForge.Application.Models.Plans;

/// <summary>A member named by a finding. <paramref name="MemberName"/> is null for a former member.</summary>
public sealed record RiskMemberResponse(Guid MemberId, string? MemberName);
