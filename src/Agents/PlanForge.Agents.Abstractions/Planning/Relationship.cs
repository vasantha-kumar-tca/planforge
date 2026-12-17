namespace PlanForge.Agents.Abstractions.Planning;

/// <summary>A labelled arrow between two diagram elements.</summary>
/// <param name="From">Where the arrow starts.</param>
/// <param name="To">Where the arrow ends.</param>
/// <param name="Label">What the interaction is, for example "Reads and writes".</param>
public sealed record Relationship(DiagramElementRef From, DiagramElementRef To, string Label);
