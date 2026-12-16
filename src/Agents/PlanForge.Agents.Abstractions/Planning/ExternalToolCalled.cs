using PlanForge.Agents.Abstractions.Streaming;

namespace PlanForge.Agents.Abstractions.Planning;

/// <summary>
/// An agent called, or tried to call, an external tool during a step. The host shows it live and never stores it: the stored
/// usage summary of the result replaces it.
/// </summary>
/// <param name="Stage">The step the agent works in.</param>
/// <param name="Update">The call, in its latest state.</param>
public sealed record ExternalToolCalled(PlanningStage Stage, ExternalToolCallUpdate Update) : PlanningUpdate;
