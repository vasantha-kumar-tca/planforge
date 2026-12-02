using ReqMapper.Application.Contracts.Models.Documents;
using ReqMapper.Application.Contracts.Models.Progress;
using ReqMapper.Application.Contracts.Services.Documents;
using ReqMapper.Domain.Documents;
using ReqMapper.Infrastructure.Progress;

namespace ReqMapper.Infrastructure.Documents;

/// <summary>
/// Passes a document's progress from the worker to everyone watching it. The channel handling is
/// the generic <see cref="ProgressHub{TKey, TItem}"/>; a document's stream ends after Ready or Failed.
/// </summary>
public sealed class IngestionProgressHub : IIngestionProgressPublisher, IIngestionProgressFeed
{
    private readonly ProgressHub<DocumentId, DocumentProgress> _hub =
        new(progress => progress.DocumentId, progress => progress.IsFinished);

    public ProgressSubscription<DocumentProgress> Subscribe(DocumentId id) => _hub.Subscribe(id);

    public void Publish(DocumentProgress progress) => _hub.Publish(progress);

    public void Close(DocumentId id) => _hub.Close(id);
}
