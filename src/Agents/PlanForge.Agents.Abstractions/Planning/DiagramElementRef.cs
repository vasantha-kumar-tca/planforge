namespace PlanForge.Agents.Abstractions.Planning;

/// <summary>A reference to one element of the diagram.</summary>
/// <param name="Kind">The kind of element.</param>
/// <param name="Name">Its name. For a container, the layer.</param>
public sealed record DiagramElementRef(DiagramElementKind Kind, string Name);
