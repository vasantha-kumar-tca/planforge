using PlanForge.Application.Contracts.Models.Documents;
using PlanForge.Application.Contracts.Models.Progress;
using PlanForge.Domain.Documents;

namespace PlanForge.Application.Contracts.Services.Documents;

/// <summary>Port: lets a caller watch the published progress of one document.</summary>
public interface IIngestionProgressFeed
{
    /// <summary>Starts receiving the document's progress from now on. The caller disposes the subscription.</summary>
    ProgressSubscription<DocumentProgress> Subscribe(DocumentId id);
}
