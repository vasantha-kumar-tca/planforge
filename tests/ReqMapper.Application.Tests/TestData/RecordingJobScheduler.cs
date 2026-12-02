using ReqMapper.Application.Contracts.Models.Documents;
using ReqMapper.Application.Contracts.Services.Documents;

namespace ReqMapper.Application.Tests.TestData;

/// <summary>A scheduler that keeps the jobs it was given and tells a test when one arrives.</summary>
internal sealed class RecordingJobScheduler(Action? onScheduled = null) : IIngestionJobScheduler
{
    public List<IngestionJob> Jobs { get; } = [];

    public ValueTask ScheduleAsync(IngestionJob job, CancellationToken cancellationToken)
    {
        Jobs.Add(job);
        onScheduled?.Invoke();
        return ValueTask.CompletedTask;
    }
}
