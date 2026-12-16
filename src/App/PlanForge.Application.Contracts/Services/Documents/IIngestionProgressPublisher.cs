using PlanForge.Application.Contracts.Models.Documents;
using PlanForge.Domain.Documents;

namespace PlanForge.Application.Contracts.Services.Documents;

/// <summary>Port: tells everyone watching a document about its new state. Never blocks and never throws for a slow watcher.</summary>
public interface IIngestionProgressPublisher
{
    void Publish(DocumentProgress progress);

    /// <summary>Ends every watcher's stream of a document that no longer exists. No event is sent.</summary>
    void Close(DocumentId id);
}
