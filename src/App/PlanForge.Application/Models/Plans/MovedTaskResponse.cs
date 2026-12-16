namespace PlanForge.Application.Models.Plans;

/// <summary>A task that a suggestion moves to another person without pinning it. The name is null for a deleted member.</summary>
public sealed record MovedTaskResponse(string TaskId, Guid MemberId, string? MemberName);
