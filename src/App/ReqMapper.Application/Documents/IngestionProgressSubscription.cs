using System.Threading.Channels;

namespace ReqMapper.Application.Documents;

/// <summary>
/// One watcher's view of a document's progress. Disposing it stops the feed from keeping
/// anything for this watcher. The feed that creates it passes the channel to read and what to do on dispose.
/// </summary>
public sealed class IngestionProgressSubscription(ChannelReader<DocumentProgress> reader, Func<ValueTask> release)
    : IAsyncDisposable
{
    /// <summary>The published states in order, until the feed completes the subscription or the token is cancelled.</summary>
    public IAsyncEnumerable<DocumentProgress> ReadAllAsync(CancellationToken cancellationToken) =>
        reader.ReadAllAsync(cancellationToken);

    public ValueTask DisposeAsync() => release();
}
