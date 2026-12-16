namespace PlanForge.Agents.Abstractions.Presentation;

/// <summary>An epic with its tasks, flattened across stories.</summary>
/// <param name="Title">The epic's title.</param>
/// <param name="EstimatedHours">The hours estimated for the epic.</param>
/// <param name="Tasks">The epic's tasks.</param>
public sealed record DeckEpic(string Title, decimal EstimatedHours, IReadOnlyList<DeckTask> Tasks);
