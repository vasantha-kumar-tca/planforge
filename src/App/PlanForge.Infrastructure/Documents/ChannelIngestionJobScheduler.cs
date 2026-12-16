using System.Threading.Channels;
using PlanForge.Application.Contracts.Models.Documents;
using PlanForge.Application.Contracts.Services.Documents;

namespace PlanForge.Infrastructure.Documents;

/// <summary>
/// Hands ingestion jobs to the <see cref="IngestionWorker"/> through an in-memory channel, in order
/// of arrival. The channel is unbounded because a job is only two IDs. It is lost when the process
/// stops, and nothing is lost with it: the document row is the job (ADR 0026), and startup
/// recovery schedules unfinished documents again.
/// </summary>
public sealed class ChannelIngestionJobScheduler : IIngestionJobScheduler
{
    private readonly Channel<IngestionJob> _jobs = Channel.CreateUnbounded<IngestionJob>(
        new UnboundedChannelOptions { SingleReader = true });

    /// <summary>Where the worker takes its jobs from.</summary>
    public ChannelReader<IngestionJob> Reader => _jobs.Reader;

    public ValueTask ScheduleAsync(IngestionJob job, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(job);

        return _jobs.Writer.WriteAsync(job, cancellationToken);
    }
}
