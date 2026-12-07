namespace ReqMapper.Agents.Abstractions.Streaming;

/// <summary>
/// Receives the draft text an agent writes while it works. A sink only displays: it must never change plan data, and
/// what it receives is never stored. A failure in a sink must not fail the agent step.
/// </summary>
public interface IAgentTextSink
{
    /// <summary>Receives one line of draft text, as written so far.</summary>
    /// <param name="update">The line; it replaces an earlier update with the same agent, attempt and line.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    ValueTask WriteAsync(AgentTextUpdate update, CancellationToken cancellationToken);
}
