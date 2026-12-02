using ReqMapper.Application.Contracts.Models.Planning;
using ReqMapper.Application.Contracts.Models.Progress;
using ReqMapper.Domain.Planning;
using ReqMapper.Infrastructure.Planning;

namespace ReqMapper.Infrastructure.Tests.Planning;

public sealed class PlanningProgressHubTests
{
    private static readonly DateTimeOffset _now = new(2026, 11, 28, 10, 0, 0, TimeSpan.Zero);

    private readonly PlanningProgressHub _hub = new();
    private readonly Guid _runGuid = Guid.NewGuid();

    [Fact]
    public async Task A_watcher_receives_the_states_published_after_it_subscribed_until_the_run_leaves_Running()
    {
        await using ProgressSubscription<PlanningRunResponse> subscription = _hub.Subscribe(new PlanningRunId(_runGuid));

        _hub.Publish(Run(nameof(PlanningRunStatus.Running), analysed: 1));
        _hub.Publish(Run(nameof(PlanningRunStatus.Running), analysed: 2));
        _hub.Publish(Run(nameof(PlanningRunStatus.Failed), analysed: 2));

        List<PlanningRunResponse> received = await ReadAllAsync(subscription);
        received.Select(run => run.ChunksAnalysed).ShouldBe([1, 2, 2]);
        received[^1].Status.ShouldBe(nameof(PlanningRunStatus.Failed));
    }

    [Fact]
    public async Task A_late_watcher_does_not_see_states_published_before_it_subscribed()
    {
        _hub.Publish(Run(nameof(PlanningRunStatus.Running), analysed: 1));
        await using ProgressSubscription<PlanningRunResponse> subscription = _hub.Subscribe(new PlanningRunId(_runGuid));

        _hub.Publish(Run(nameof(PlanningRunStatus.Failed), analysed: 5));

        (await ReadAllAsync(subscription)).ShouldHaveSingleItem().ChunksAnalysed.ShouldBe(5);
    }

    [Fact]
    public async Task Watchers_only_see_the_run_they_watch()
    {
        await using ProgressSubscription<PlanningRunResponse> subscription = _hub.Subscribe(new PlanningRunId(_runGuid));

        _hub.Publish(Run(nameof(PlanningRunStatus.Failed), runId: Guid.NewGuid()));
        _hub.Publish(Run(nameof(PlanningRunStatus.Failed)));

        (await ReadAllAsync(subscription)).ShouldHaveSingleItem().RunId.ShouldBe(_runGuid);
    }

    [Fact]
    public async Task Disposing_the_subscription_ends_the_feed_and_later_states_are_not_kept_for_it()
    {
        ProgressSubscription<PlanningRunResponse> subscription = _hub.Subscribe(new PlanningRunId(_runGuid));
        _hub.Publish(Run(nameof(PlanningRunStatus.Running), analysed: 1));

        await subscription.DisposeAsync();
        _hub.Publish(Run(nameof(PlanningRunStatus.Running), analysed: 2));

        (await ReadAllAsync(subscription)).ShouldHaveSingleItem().ChunksAnalysed.ShouldBe(1);
    }

    [Fact]
    public void Publishing_for_a_run_nobody_watches_does_nothing()
    {
        Should.NotThrow(() => _hub.Publish(Run(nameof(PlanningRunStatus.Failed))));
    }

    private PlanningRunResponse Run(string status, int analysed = 0, Guid? runId = null) =>
        new(runId ?? _runGuid, Guid.NewGuid(), status, "Analysing", analysed, 10, null, false, _now, _now);

    private static async Task<List<PlanningRunResponse>> ReadAllAsync(ProgressSubscription<PlanningRunResponse> subscription)
    {
        List<PlanningRunResponse> received = [];
        await foreach (PlanningRunResponse run in subscription.ReadAllAsync(TestContext.Current.CancellationToken))
        {
            received.Add(run);
        }

        return received;
    }
}
