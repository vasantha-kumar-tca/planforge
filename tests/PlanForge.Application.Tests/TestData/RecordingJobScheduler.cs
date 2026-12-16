using PlanForge.Application.Contracts.Models.Documents;
using PlanForge.Application.Contracts.Services.Documents;

namespace PlanForge.Application.Tests.TestData;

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
