using System.Threading.Channels;
using ReqMapper.Application.Contracts.Models.Progress;

namespace ReqMapper.Infrastructure.Progress;

/// <summary>
/// Passes progress items from a worker to everyone watching one key (Observer). Each watcher
/// gets its own small channel that drops its oldest entry when full, so a slow browser loses
/// intermediate items but never the newest, and the publisher never waits for it. After an item
/// that <paramref name="isFinished"/> accepts, the watcher's channel is completed, so reading ends cleanly.
/// </summary>
/// <typeparam name="TKey">What is watched, for example a document or a planning run.</typeparam>
/// <typeparam name="TItem">One published state.</typeparam>
/// <param name="keyOf">Tells which key an item belongs to.</param>
/// <param name="isFinished">True for an item after which nothing more is published for its key.</param>
internal sealed class ProgressHub<TKey, TItem>(Func<TItem, TKey> keyOf, Func<TItem, bool> isFinished)
    where TKey : notnull
{
    private const int WatcherCapacity = 16;

    private readonly object _gate = new();
    private readonly Dictionary<TKey, List<Channel<TItem>>> _watchers = [];

    public ProgressSubscription<TItem> Subscribe(TKey key)
    {
        Channel<TItem> channel = Channel.CreateBounded<TItem>(
            new BoundedChannelOptions(WatcherCapacity)
            {
                FullMode = BoundedChannelFullMode.DropOldest,
                SingleReader = true,
                SingleWriter = false,
            });

        lock (_gate)
        {
            if (!_watchers.TryGetValue(key, out List<Channel<TItem>>? channels))
            {
                channels = [];
                _watchers[key] = channels;
            }

            channels.Add(channel);
        }

        return new ProgressSubscription<TItem>(channel.Reader, () => Release(key, channel));
    }

    public void Publish(TItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        // Writing to a bounded DropOldest channel never blocks, so holding the lock is safe.
        lock (_gate)
        {
            if (!_watchers.TryGetValue(keyOf(item), out List<Channel<TItem>>? channels))
            {
                return;
            }

            bool finished = isFinished(item);
            foreach (Channel<TItem> channel in channels)
            {
                channel.Writer.TryWrite(item);
                if (finished)
                {
                    channel.Writer.TryComplete();
                }
            }
        }
    }

    /// <summary>Ends every watcher's stream of a key that no longer exists. No item is sent.</summary>
    public void Close(TKey key)
    {
        lock (_gate)
        {
            if (!_watchers.TryGetValue(key, out List<Channel<TItem>>? channels))
            {
                return;
            }

            foreach (Channel<TItem> channel in channels)
            {
                channel.Writer.TryComplete();
            }
        }
    }

    private ValueTask Release(TKey key, Channel<TItem> channel)
    {
        lock (_gate)
        {
            if (_watchers.TryGetValue(key, out List<Channel<TItem>>? channels))
            {
                channels.Remove(channel);
                if (channels.Count == 0)
                {
                    _watchers.Remove(key);
                }
            }
        }

        channel.Writer.TryComplete();
        return ValueTask.CompletedTask;
    }
}
