namespace ReqMapper.Agents.Abstractions.Planning;

/// <summary>The proposed technology stack: one choice per layer.</summary>
/// <param name="Choices">The choices, one per layer.</param>
public sealed record TechBlueprint(IReadOnlyList<TechChoice> Choices);
