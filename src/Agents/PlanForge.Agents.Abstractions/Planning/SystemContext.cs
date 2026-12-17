namespace PlanForge.Agents.Abstractions.Planning;

/// <summary>The people, external systems and relationships around the choices of a blueprint.</summary>
/// <param name="People">The user roles.</param>
/// <param name="ExternalSystems">The systems outside the proposed solution.</param>
/// <param name="Relationships">The labelled arrows between people, containers and external systems.</param>
public sealed record SystemContext(
    IReadOnlyList<ContextPerson> People,
    IReadOnlyList<ExternalSystem> ExternalSystems,
    IReadOnlyList<Relationship> Relationships)
{
    /// <summary>The verified user flows. <see langword="null"/> for blueprints stored before flows; empty when none were found.</summary>
    public IReadOnlyList<SequenceFlow>? Flows { get; init; }
}
