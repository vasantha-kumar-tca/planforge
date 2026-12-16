namespace PlanForge.Agents.Abstractions.Presentation;

/// <summary>The headline figures of a plan version.</summary>
/// <param name="EpicCount">The number of epics.</param>
/// <param name="StoryCount">The number of stories.</param>
/// <param name="TaskCount">The number of tasks.</param>
/// <param name="EstimatedHours">The hours estimated for all tasks.</param>
/// <param name="AssignedHours">The hours given to team members.</param>
/// <param name="UnassignedHours">The hours nobody could take.</param>
/// <param name="SkillGapHours">The hours of work that nobody has the skill for.</param>
/// <param name="SkillGapTaskCount">The number of tasks that nobody has the skill for.</param>
public sealed record DeckTotals(
    int EpicCount, int StoryCount, int TaskCount, decimal EstimatedHours, decimal AssignedHours, decimal UnassignedHours, decimal SkillGapHours, int SkillGapTaskCount);
