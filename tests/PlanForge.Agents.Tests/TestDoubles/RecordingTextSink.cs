using PlanForge.Agents.Abstractions.Streaming;

namespace PlanForge.Agents.Tests.TestDoubles;

/// <summary>A sink that keeps what it receives and when (by the clock it is given), or fails on request.</summary>
internal sealed class RecordingTextSink(TimeProvider? time = null) : IAgentTextSink
{
    public List<AgentTextUpdate> Updates { get; } = [];

    public List<DateTimeOffset> ReceivedAt { get; } = [];

    /// <summary>Thrown by every write when set.</summary>
    public Exception? Failure { get; init; }

    public ValueTask WriteAsync(AgentTextUpdate update, CancellationToken cancellationToken)
    {
        Updates.Add(update);
        ReceivedAt.Add((time ?? TimeProvider.System).GetUtcNow());

        return Failure is null ? ValueTask.CompletedTask : throw Failure;
    }
}
