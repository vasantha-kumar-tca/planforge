using System.Threading.Channels;

namespace ReqMapper.Application.Contracts.Models.Progress;

/// <summary>
/// One watcher's view of a feed of progress items. Disposing it stops the hub from keeping
/// anything for this watcher. The hub that creates it passes the channel to read and what to do on dispose.
/// </summary>
public sealed class ProgressSubscription<T>(ChannelReader<T> reader, Func<ValueTask> release) : IAsyncDisposable
{
    /// <summary>The published items in order, until the hub completes the subscription or the token is cancelled.</summary>
    public IAsyncEnumerable<T> ReadAllAsync(CancellationToken cancellationToken) =>
        reader.ReadAllAsync(cancellationToken);

    public ValueTask DisposeAsync() => release();
}
