namespace PlanForge.Application.Models.Planning;

/// <summary>A labelled arrow between two diagram nodes, by their ids. <paramref name="Step"/> is its place in the story, from 1 with no gaps (ADR 0067).</summary>
public sealed record DiagramRelationshipResponse(string FromId, string ToId, string Label, int Step);
