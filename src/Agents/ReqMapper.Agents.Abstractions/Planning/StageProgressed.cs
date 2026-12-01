namespace ReqMapper.Agents.Abstractions.Planning;

/// <summary>A step made progress.</summary>
/// <param name="Stage">The step.</param>
/// <param name="AgentName">The agent at work, or <see langword="null"/> when a step has none.</param>
/// <param name="Done">How many units are finished.</param>
/// <param name="Total">How many units there are in all.</param>
public sealed record StageProgressed(PlanningStage Stage, string? AgentName, int Done, int Total) : PlanningUpdate;
