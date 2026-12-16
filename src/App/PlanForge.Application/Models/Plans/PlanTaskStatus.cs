namespace PlanForge.Application.Models.Plans;

/// <summary>
/// Where a task stands in the allocation. Each task is exactly one of these, so hours and counts never overlap:
/// a task with no assignee because nobody has the skill is a skill gap, not also unassigned.
/// </summary>
public enum PlanTaskStatus
{
    /// <summary>At least one member works on the task.</summary>
    Assigned,

    /// <summary>Qualified members exist, but none has capacity left.</summary>
    Unassigned,

    /// <summary>No member holds the skill at the needed proficiency.</summary>
    SkillGap,
}
