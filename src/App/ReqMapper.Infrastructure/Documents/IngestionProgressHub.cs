using System.Threading.Channels;
using ReqMapper.Application.Documents;
using ReqMapper.Domain.Documents;

namespace ReqMapper.Infrastructure.Documents;

/// <summary>
/// Passes a document's progress from the worker to everyone watching it (Observer). Each watcher
/// gets its own small channel that drops its oldest entry when full, so a slow browser loses
/// percentages and stages but never the newest event, and the worker never waits for it. After a
/// finished state (Ready or Failed) the watcher's channel is completed, so reading ends cleanly.
/// </summary>
public sealed class IngestionProgressHub : IIngestionProgressPublisher, IIngestionProgressFeed
{
    private const int WatcherCapacity = 16;

    private readonly object _gate = new();
    private readonly Dictionary<DocumentId, List<Channel<DocumentProgress>>> _watchers = [];

    public IngestionProgressSubscription Subscribe(DocumentId id)
    {
        Channel<DocumentProgress> channel = Channel.CreateBounded<DocumentProgress>(
            new BoundedChannelOptions(WatcherCapacity)
            {
                FullMode = BoundedChannelFullMode.DropOldest,
                SingleReader = true,
                SingleWriter = false,
            });

        lock (_gate)
        {
            if (!_watchers.TryGetValue(id, out List<Channel<DocumentProgress>>? channels))
            {
                channels = [];
                _watchers[id] = channels;
            }

            channels.Add(channel);
        }

        return new IngestionProgressSubscription(channel.Reader, () => Release(id, channel));
    }

    public void Publish(DocumentProgress progress)
    {
        ArgumentNullException.ThrowIfNull(progress);

        // Writing to a bounded DropOldest channel never blocks, so holding the lock is safe.
        lock (_gate)
        {
            if (!_watchers.TryGetValue(progress.DocumentId, out List<Channel<DocumentProgress>>? channels))
            {
                return;
            }

            foreach (Channel<DocumentProgress> channel in channels)
            {
                channel.Writer.TryWrite(progress);
                if (progress.IsFinished)
                {
                    channel.Writer.TryComplete();
                }
            }
        }
    }

    public void Close(DocumentId id)
    {
        lock (_gate)
        {
            if (!_watchers.TryGetValue(id, out List<Channel<DocumentProgress>>? channels))
            {
                return;
            }

            foreach (Channel<DocumentProgress> channel in channels)
            {
                channel.Writer.TryComplete();
            }
        }
    }

    private ValueTask Release(DocumentId id, Channel<DocumentProgress> channel)
    {
        lock (_gate)
        {
            if (_watchers.TryGetValue(id, out List<Channel<DocumentProgress>>? channels))
            {
                channels.Remove(channel);
                if (channels.Count == 0)
                {
                    _watchers.Remove(id);
                }
            }
        }

        channel.Writer.TryComplete();
        return ValueTask.CompletedTask;
    }
}
