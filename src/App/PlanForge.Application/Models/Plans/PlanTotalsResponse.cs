namespace PlanForge.Application.Models.Plans;

/// <summary>
/// Counts and hour sums over the whole plan, so the page does not add them up. Each task is exactly one of
/// assigned, unassigned or skill gap, so <c>EstimatedHours = AssignedHours + UnassignedHours + SkillGapHours</c>.
/// </summary>
public sealed record PlanTotalsResponse(
    int EpicCount,
    int StoryCount,
    int TaskCount,
    decimal EstimatedHours,
    decimal AssignedHours,
    decimal UnassignedHours,
    decimal SkillGapHours,
    int UnassignedTaskCount,
    int SkillGapTaskCount);
