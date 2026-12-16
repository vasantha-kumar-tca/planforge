using PlanForge.Domain.Documents;

namespace PlanForge.Application.Contracts.Services.Documents;

/// <summary>Port: stops the ingestion job of a document that is being deleted.</summary>
public interface IIngestionCancellation
{
    /// <summary>Returns once the document's job is no longer running. Does nothing when no job is running.</summary>
    Task StopProcessingAsync(DocumentId id, CancellationToken cancellationToken);
}
