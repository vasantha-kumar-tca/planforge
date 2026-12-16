using PlanForge.Application.Contracts.Models.Documents;

namespace PlanForge.Application.Contracts.Services.Documents;

/// <summary>Port: hands ingestion jobs to the background worker, in order of arrival.</summary>
public interface IIngestionJobScheduler
{
    ValueTask ScheduleAsync(IngestionJob job, CancellationToken cancellationToken);
}
