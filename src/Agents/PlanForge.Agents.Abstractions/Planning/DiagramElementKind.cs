namespace PlanForge.Agents.Abstractions.Planning;

/// <summary>What kind of element one end of a <see cref="Relationship"/> is.</summary>
public enum DiagramElementKind
{
    /// <summary>A user role.</summary>
    Person,

    /// <summary>A choice of the blueprint, named by its layer.</summary>
    Container,

    /// <summary>A system outside the proposed solution.</summary>
    ExternalSystem,
}
