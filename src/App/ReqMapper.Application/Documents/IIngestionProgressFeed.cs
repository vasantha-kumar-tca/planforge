using ReqMapper.Application.Progress;
using ReqMapper.Domain.Documents;

namespace ReqMapper.Application.Documents;

/// <summary>Port: lets a caller watch the published progress of one document.</summary>
public interface IIngestionProgressFeed
{
    /// <summary>Starts receiving the document's progress from now on. The caller disposes the subscription.</summary>
    ProgressSubscription<DocumentProgress> Subscribe(DocumentId id);
}
