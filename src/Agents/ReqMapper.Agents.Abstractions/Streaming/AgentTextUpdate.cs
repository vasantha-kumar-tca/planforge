namespace ReqMapper.Agents.Abstractions.Streaming;

/// <summary>
/// One line of an agent's draft text, as written so far. A draft is never plan data and is never stored: the verified
/// result of the step replaces it. A line carries its whole text so far, not a new piece, so a receiver replaces the
/// line with the same <paramref name="Line"/> and a repeated or missed update can never show text twice.
/// </summary>
/// <param name="AgentName">The agent writing, a constant of <c>AgentNames</c>.</param>
/// <param name="Attempt">The answer the line belongs to, from 1. It rises when the agent is asked again after an unusable answer, and the receiver then drops the lines of the earlier attempt.</param>
/// <param name="Line">The position of the line within the attempt, from 1.</param>
/// <param name="Text">The line's text so far, plain text, never empty and capped in length.</param>
public sealed record AgentTextUpdate(string AgentName, int Attempt, int Line, string Text);
