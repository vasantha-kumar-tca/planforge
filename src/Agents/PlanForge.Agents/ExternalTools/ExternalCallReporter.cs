using Microsoft.Extensions.Logging;
using PlanForge.Agents.Abstractions.Streaming;

namespace PlanForge.Agents.ExternalTools;

/// <summary>
/// Passes the state of each external tool call to the optional <see cref="IExternalToolCallSink"/>. A sink only displays, so a
/// sink that throws is logged once and switched off for the rest of the step, and the call goes on. Only cancellation by the
/// caller propagates. With no sink it does nothing (Null Object). One reporter serves every guard of a step.
/// </summary>
internal sealed partial class ExternalCallReporter(IExternalToolCallSink? sink, ILogger logger)
{
    private int _switchedOff;

    /// <summary>Reports one update.</summary>
    public async ValueTask ReportAsync(ExternalToolCallUpdate update, CancellationToken cancellationToken)
    {
        if (sink is null || Volatile.Read(ref _switchedOff) == 1)
        {
            return;
        }

        try
        {
            await sink.CallReportedAsync(update, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            if (Interlocked.Exchange(ref _switchedOff, 1) == 0)
            {
                LogSinkFailed(exception, update.AgentName);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The external call sink failed while agent {AgentName} worked; its call lines stop for this step.")]
    private partial void LogSinkFailed(Exception exception, string agentName);
}
