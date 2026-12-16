using PlanForge.Domain.ResourcePool;

namespace PlanForge.Application.Helpers.ResourcePool;

/// <summary>The team a member form names, or none. A wrapper because a <c>Result</c> cannot hold <see langword="null"/>.</summary>
internal sealed record MemberTeam(Team? Team);
