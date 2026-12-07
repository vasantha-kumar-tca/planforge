using ReqMapper.Agents.Abstractions.Streaming;

namespace ReqMapper.Agents.Abstractions.Planning;

/// <summary>
/// An agent wrote a line of draft text during a step. The host shows it live and never stores it: the verified
/// result of the step replaces it.
/// </summary>
/// <param name="Stage">The step the agent works in.</param>
/// <param name="Update">The line, as written so far.</param>
public sealed record AgentTextWritten(PlanningStage Stage, AgentTextUpdate Update) : PlanningUpdate;
