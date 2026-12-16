namespace PlanForge.Agents.Abstractions.Planning;

/// <summary>One technical task of the plan. A task belongs to exactly one story.</summary>
/// <param name="TaskId">The identifier of the task within the plan, for example <c>T3</c>.</param>
/// <param name="StoryId">The story the task belongs to.</param>
/// <param name="Title">A short title.</param>
/// <param name="Layer">The layer of the system the task belongs to.</param>
/// <param name="SkillName">The skill the task needs, as a person reads it.</param>
/// <param name="SkillKey">The normalised key of that skill.</param>
/// <param name="MinimumProficiency">The lowest proficiency a member needs.</param>
/// <param name="EstimatedHours">The estimate in hours.</param>
/// <param name="DependsOn">The identifiers of the tasks that must finish first.</param>
public sealed record PlanTask(
    string TaskId,
    string StoryId,
    string Title,
    string Layer,
    string SkillName,
    string SkillKey,
    int MinimumProficiency,
    decimal EstimatedHours,
    IReadOnlyList<string> DependsOn);
