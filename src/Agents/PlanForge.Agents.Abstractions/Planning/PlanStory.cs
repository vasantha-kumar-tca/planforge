namespace PlanForge.Agents.Abstractions.Planning;

/// <summary>A slice of value that can be shown on its own. A story belongs to one epic and holds tasks.</summary>
/// <param name="StoryId">The identifier of the story within the plan, for example <c>S1.2</c> (epic 1, story 2).</param>
/// <param name="EpicId">The epic the story belongs to.</param>
/// <param name="Title">A short title.</param>
/// <param name="Description">One plain sentence about the story, or <see langword="null"/> when there is none.</param>
public sealed record PlanStory(string StoryId, string EpicId, string Title, string? Description);
