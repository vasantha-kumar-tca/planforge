namespace PlanForge.Application.Models.Plans;

/// <summary>
/// A task whose estimate or assignments differ between two versions, or that exists in one of them only (the missing side
/// has 0 hours and no assignments).
/// </summary>
public sealed record TaskChangeResponse(
    string TaskId,
    string Title,
    decimal FromEstimatedHours,
    decimal ToEstimatedHours,
    IReadOnlyList<TaskAssignmentResponse> FromAssignments,
    IReadOnlyList<TaskAssignmentResponse> ToAssignments);
