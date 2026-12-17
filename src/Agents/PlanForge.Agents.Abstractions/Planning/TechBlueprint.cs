using PlanForge.Agents.Abstractions.ExternalTools;

namespace PlanForge.Agents.Abstractions.Planning;

/// <summary>The proposed technology stack: one choice per layer.</summary>
/// <param name="Choices">The choices, one per layer.</param>
public sealed record TechBlueprint(IReadOnlyList<TechChoice> Choices)
{
    /// <summary>What the external tools did while the blueprint was made. <see langword="null"/> when the agent had none, and for blueprints stored before this was recorded.</summary>
    public ExternalToolUsage? ExternalTools { get; init; }

    /// <summary>The people, external systems and arrows around the choices. <see langword="null"/> for blueprints stored before diagrams.</summary>
    public SystemContext? Context { get; init; }
}
