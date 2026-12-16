namespace PlanForge.Application.Models.Plans;

/// <summary>Hours of one task given to one member. The name is null when the member was deleted since.</summary>
public sealed record TaskAssignmentResponse(Guid MemberId, string? MemberName, decimal Hours);
