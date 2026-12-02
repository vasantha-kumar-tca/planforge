using System.Threading.Channels;
using ReqMapper.Application.Contracts.Models.Planning;
using ReqMapper.Application.Contracts.Services.Planning;

namespace ReqMapper.Infrastructure.Planning;

/// <summary>
/// Hands planning jobs to the <see cref="PlanningJobWorker"/> through an in-memory channel, in order of
/// arrival. The channel is unbounded because a job is two IDs and a kind. It is lost when the process
/// stops, and nothing is lost with it: the run row is the job (ADR 0026), and startup recovery queues
/// unfinished runs again.
/// </summary>
public sealed class ChannelPlanningJobScheduler : IPlanningJobScheduler
{
    private readonly Channel<PlanningJob> _jobs = Channel.CreateUnbounded<PlanningJob>(
        new UnboundedChannelOptions { SingleReader = true });

    /// <summary>Where the worker takes its jobs from.</summary>
    public ChannelReader<PlanningJob> Reader => _jobs.Reader;

    public ValueTask ScheduleAsync(PlanningJob job, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(job);

        return _jobs.Writer.WriteAsync(job, cancellationToken);
    }
}
