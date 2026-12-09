namespace ReqMapper.Agents.Abstractions.Presentation;

/// <summary>A task with who was given it.</summary>
/// <param name="Title">The task's title.</param>
/// <param name="SkillName">The skill the task needs.</param>
/// <param name="EstimatedHours">The hours estimated for the task.</param>
/// <param name="Assignments">The members who were given the task; empty when nobody could take it.</param>
/// <param name="UnassignedReason">Why nobody could take the task; <see langword="null"/> when it is assigned.</param>
public sealed record DeckTask(
    string Title, string SkillName, decimal EstimatedHours, IReadOnlyList<DeckAssignment> Assignments, string? UnassignedReason);
