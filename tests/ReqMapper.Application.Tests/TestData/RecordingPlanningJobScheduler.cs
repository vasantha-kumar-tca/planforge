using ReqMapper.Application.Contracts.Models.Planning;
using ReqMapper.Application.Contracts.Services.Planning;

namespace ReqMapper.Application.Tests.TestData;

/// <summary>A planning scheduler that keeps the jobs it was given and tells a test when one arrives.</summary>
internal sealed class RecordingPlanningJobScheduler : IPlanningJobScheduler
{
    public List<PlanningJob> Jobs { get; } = [];

    public Action? OnScheduled { get; set; }

    public ValueTask ScheduleAsync(PlanningJob job, CancellationToken cancellationToken)
    {
        Jobs.Add(job);
        OnScheduled?.Invoke();
        return ValueTask.CompletedTask;
    }
}
