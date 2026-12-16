namespace PlanForge.Application.Contracts.Models.Planning;

/// <summary>
/// One line of an agent's draft text, as written so far. A draft is never stored: the verified result replaces it.
/// The line holds its whole text so far, so a client replaces the line with the same number and never appends.
/// </summary>
/// <param name="Stage">The planning stage that is writing, or empty for the commentary on a plan version.</param>
/// <param name="AgentName">The agent writing.</param>
/// <param name="Attempt">The answer the line belongs to; it rises when the agent is asked again.</param>
/// <param name="Line">The position of the line within the attempt, from 1.</param>
/// <param name="Text">The line's text so far.</param>
public sealed record AgentTextResponse(string Stage, string AgentName, int Attempt, int Line, string Text);
