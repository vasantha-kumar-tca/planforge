namespace PlanForge.Application.Models.Plans;

/// <summary>
/// Hours and counts over a set of tasks, computed in C#. <c>EstimatedHours</c> is the sum of the other three hour
/// figures, and each count is the number of tasks with that status.
/// </summary>
public sealed record PlanRollupResponse(
    int TaskCount,
    decimal EstimatedHours,
    decimal AssignedHours,
    decimal UnassignedHours,
    decimal SkillGapHours,
    int UnassignedTaskCount,
    int SkillGapTaskCount);
