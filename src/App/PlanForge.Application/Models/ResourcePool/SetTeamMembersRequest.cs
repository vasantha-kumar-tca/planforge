namespace PlanForge.Application.Models.ResourcePool;

/// <summary>The members a team has afterwards: exactly this list.</summary>
public sealed record SetTeamMembersRequest(IReadOnlyList<Guid> MemberIds);
