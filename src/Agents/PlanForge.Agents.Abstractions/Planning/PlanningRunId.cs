namespace PlanForge.Agents.Abstractions.Planning;

/// <summary>The identifier of one planning run. The host creates it; the library uses it to name checkpoints.</summary>
/// <param name="Value">The underlying identifier.</param>
public readonly record struct PlanningRunId(Guid Value);
