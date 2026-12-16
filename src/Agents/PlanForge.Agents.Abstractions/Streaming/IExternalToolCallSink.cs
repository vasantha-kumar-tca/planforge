namespace PlanForge.Agents.Abstractions.Streaming;

/// <summary>
/// Receives one report for each external tool call an agent makes, while the agent works. A sink only displays: it must never
/// change plan data, and what it receives is never stored. A failure in a sink must not fail the agent step.
/// </summary>
public interface IExternalToolCallSink
{
    /// <summary>Receives the state of one call.</summary>
    /// <param name="update">The call; it replaces an earlier update with the same agent and call number.</param>
    /// <param name="cancellationToken">Cancels the report.</param>
    ValueTask CallReportedAsync(ExternalToolCallUpdate update, CancellationToken cancellationToken);
}
