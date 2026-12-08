using ReqMapper.Agents.Abstractions.Streaming;

namespace ReqMapper.Agents.Tests.TestDoubles;

/// <summary>A call sink that keeps what it receives, or fails on request.</summary>
internal sealed class RecordingCallSink : IExternalToolCallSink
{
    public List<ExternalToolCallUpdate> Updates { get; } = [];

    /// <summary>Thrown by every report when set.</summary>
    public Exception? Failure { get; init; }

    public ValueTask CallReportedAsync(ExternalToolCallUpdate update, CancellationToken cancellationToken)
    {
        Updates.Add(update);

        return Failure is null ? ValueTask.CompletedTask : throw Failure;
    }
}
