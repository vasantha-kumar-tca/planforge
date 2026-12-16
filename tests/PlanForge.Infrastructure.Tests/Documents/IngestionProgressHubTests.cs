using PlanForge.Application.Contracts.Models.Documents;
using PlanForge.Application.Contracts.Models.Progress;
using PlanForge.Domain.Documents;
using PlanForge.Infrastructure.Documents;

namespace PlanForge.Infrastructure.Tests.Documents;

public sealed class IngestionProgressHubTests
{
    private const int WatcherCapacity = 16;

    private readonly IngestionProgressHub _hub = new();
    private readonly DocumentId _id = DocumentId.New();

    [Fact]
    public async Task A_watcher_receives_the_published_states_in_order_until_the_document_is_finished()
    {
        await using ProgressSubscription<DocumentProgress> subscription = _hub.Subscribe(_id);

        _hub.Publish(Progress(DocumentStatus.Checking));
        _hub.Publish(Progress(DocumentStatus.Extracting, percent: 40));
        _hub.Publish(Progress(DocumentStatus.Ready, chunkCount: 3));

        List<DocumentProgress> received = await ReadAllAsync(subscription);
        received.Select(progress => progress.Status).ShouldBe([DocumentStatus.Checking, DocumentStatus.Extracting, DocumentStatus.Ready]);
        received[1].Percent.ShouldBe(40);
        received[2].ChunkCount.ShouldBe(3);
    }

    [Fact]
    public async Task A_failed_document_also_ends_the_feed()
    {
        await using ProgressSubscription<DocumentProgress> subscription = _hub.Subscribe(_id);

        _hub.Publish(Progress(DocumentStatus.Failed));

        (await ReadAllAsync(subscription)).ShouldHaveSingleItem().Status.ShouldBe(DocumentStatus.Failed);
    }

    [Fact]
    public async Task Closing_a_document_ends_its_watchers_without_an_event_and_leaves_other_documents_open()
    {
        var other = DocumentId.New();
        await using ProgressSubscription<DocumentProgress> watcher = _hub.Subscribe(_id);
        await using ProgressSubscription<DocumentProgress> otherWatcher = _hub.Subscribe(other);

        _hub.Close(_id);
        _hub.Publish(new DocumentProgress(other, DocumentStatus.Ready, null, 1, null));

        (await ReadAllAsync(watcher)).ShouldBeEmpty();
        (await ReadAllAsync(otherWatcher)).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task A_late_watcher_sees_only_what_is_published_after_it_subscribed()
    {
        _hub.Publish(Progress(DocumentStatus.Checking));
        await using ProgressSubscription<DocumentProgress> subscription = _hub.Subscribe(_id);

        _hub.Publish(Progress(DocumentStatus.Ready));

        (await ReadAllAsync(subscription)).ShouldHaveSingleItem().Status.ShouldBe(DocumentStatus.Ready);
    }

    [Fact]
    public async Task Every_watcher_of_a_document_gets_every_state()
    {
        await using ProgressSubscription<DocumentProgress> first = _hub.Subscribe(_id);
        await using ProgressSubscription<DocumentProgress> second = _hub.Subscribe(_id);

        _hub.Publish(Progress(DocumentStatus.Chunking));
        _hub.Publish(Progress(DocumentStatus.Ready));

        (await ReadAllAsync(first)).Count.ShouldBe(2);
        (await ReadAllAsync(second)).Count.ShouldBe(2);
    }

    [Fact]
    public async Task Watchers_only_see_the_document_they_watch()
    {
        await using ProgressSubscription<DocumentProgress> subscription = _hub.Subscribe(_id);

        _hub.Publish(new DocumentProgress(DocumentId.New(), DocumentStatus.Failed, null, null, null));
        _hub.Publish(Progress(DocumentStatus.Ready));

        (await ReadAllAsync(subscription)).ShouldHaveSingleItem().DocumentId.ShouldBe(_id);
    }

    [Fact]
    public async Task A_slow_watcher_loses_the_oldest_states_but_never_the_final_one()
    {
        await using ProgressSubscription<DocumentProgress> subscription = _hub.Subscribe(_id);

        for (int percent = 0; percent < WatcherCapacity * 3; percent++)
        {
            _hub.Publish(Progress(DocumentStatus.Extracting, percent));
        }

        _hub.Publish(Progress(DocumentStatus.Ready));

        List<DocumentProgress> received = await ReadAllAsync(subscription);
        received.Count.ShouldBe(WatcherCapacity);
        received[^1].Status.ShouldBe(DocumentStatus.Ready);
    }

    [Fact]
    public async Task Disposing_the_subscription_ends_the_feed_and_later_states_are_not_kept_for_it()
    {
        ProgressSubscription<DocumentProgress> subscription = _hub.Subscribe(_id);
        _hub.Publish(Progress(DocumentStatus.Checking));

        await subscription.DisposeAsync();
        _hub.Publish(Progress(DocumentStatus.Extracting));

        (await ReadAllAsync(subscription)).ShouldHaveSingleItem().Status.ShouldBe(DocumentStatus.Checking);
    }

    [Fact]
    public void Publishing_for_a_document_nobody_watches_does_nothing()
    {
        Should.NotThrow(() => _hub.Publish(Progress(DocumentStatus.Ready)));
    }

    private DocumentProgress Progress(DocumentStatus status, int? percent = null, int? chunkCount = null) =>
        new(_id, status, percent, chunkCount, null);

    private static async Task<List<DocumentProgress>> ReadAllAsync(ProgressSubscription<DocumentProgress> subscription)
    {
        List<DocumentProgress> received = [];
        await foreach (DocumentProgress progress in subscription.ReadAllAsync(TestContext.Current.CancellationToken))
        {
            received.Add(progress);
        }

        return received;
    }
}
