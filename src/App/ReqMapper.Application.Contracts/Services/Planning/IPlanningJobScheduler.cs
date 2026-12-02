using ReqMapper.Application.Contracts.Models.Planning;

namespace ReqMapper.Application.Contracts.Services.Planning;

/// <summary>
/// Port: hands planning jobs to the background worker, in order of arrival. The scheduler may lose jobs
/// when the host stops; nothing is lost with them, because the run row is the job and startup
/// recovery queues unfinished runs again (ADR 0026).
/// </summary>
public interface IPlanningJobScheduler
{
    ValueTask ScheduleAsync(PlanningJob job, CancellationToken cancellationToken);
}
