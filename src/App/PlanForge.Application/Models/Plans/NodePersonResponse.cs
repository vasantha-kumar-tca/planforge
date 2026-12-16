namespace PlanForge.Application.Models.Plans;

/// <summary>
/// A member on an epic or story: the hours assigned on its tasks and how many of its stories the member owns.
/// The name is null when the member was deleted since.
/// </summary>
public sealed record NodePersonResponse(Guid MemberId, string? MemberName, decimal AssignedHours, int OwnedStoryCount);
