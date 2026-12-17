namespace PlanForge.Application.Models.Planning;

/// <summary>
/// The C4 container diagram of a blueprint: nodes in bands, and the arrows between them. <paramref name="Legacy"/> is
/// true for a blueprint stored before diagrams, which has containers only.
/// </summary>
public sealed record ArchitectureViewResponse(
    IReadOnlyList<DiagramNodeResponse> Nodes,
    IReadOnlyList<DiagramRelationshipResponse> Relationships,
    bool Legacy);
