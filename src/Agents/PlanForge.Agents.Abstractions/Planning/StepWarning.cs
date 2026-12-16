namespace PlanForge.Agents.Abstractions.Planning;

/// <summary>A step finished, but with a limitation the user should know about. At most one per step and code.</summary>
/// <param name="Stage">The step.</param>
/// <param name="AgentName">The agent that ran with the limitation.</param>
/// <param name="Code">What the limitation is.</param>
public sealed record StepWarning(PlanningStage Stage, string AgentName, WarningCode Code) : PlanningUpdate;
