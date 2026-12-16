namespace PlanForge.Application.Models.Plans;

/// <summary>One pin of a suggestion: the task goes whole to the person. The name is null for a deleted member.</summary>
public sealed record SuggestedPinResponse(string TaskId, Guid MemberId, string? MemberName);
