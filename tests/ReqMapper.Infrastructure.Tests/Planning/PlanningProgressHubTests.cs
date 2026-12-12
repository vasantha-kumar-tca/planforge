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
        await using ProgressSubscription<PlanningRunEvent> subscription = _hub.Subscribe(new PlanningRunId(_runGuid));

        _hub.Publish(Run(nameof(PlanningRunStatus.Running), analysed: 1));
        _hub.Publish(Run(nameof(PlanningRunStatus.Running), analysed: 2));
        _hub.Publish(Run(nameof(PlanningRunStatus.Failed), analysed: 2));

        List<PlanningRunResponse> received = await ReadSnapshotsAsync(subscription);
        received.Select(run => run.ChunksAnalysed).ShouldBe([1, 2, 2]);
        received[^1].Status.ShouldBe(nameof(PlanningRunStatus.Failed));
    }

    [Fact]
    public async Task A_late_watcher_does_not_see_states_published_before_it_subscribed()
    {
        _hub.Publish(Run(nameof(PlanningRunStatus.Running), analysed: 1));
        await using ProgressSubscription<PlanningRunEvent> subscription = _hub.Subscribe(new PlanningRunId(_runGuid));

        _hub.Publish(Run(nameof(PlanningRunStatus.Failed), analysed: 5));

        (await ReadSnapshotsAsync(subscription)).ShouldHaveSingleItem().ChunksAnalysed.ShouldBe(5);
    }

    [Fact]
    public async Task Watchers_only_see_the_run_they_watch()
    {
        await using ProgressSubscription<PlanningRunEvent> subscription = _hub.Subscribe(new PlanningRunId(_runGuid));

        _hub.Publish(Run(nameof(PlanningRunStatus.Failed), runId: Guid.NewGuid()));
        _hub.Publish(Run(nameof(PlanningRunStatus.Failed)));

        (await ReadSnapshotsAsync(subscription)).ShouldHaveSingleItem().RunId.ShouldBe(_runGuid);
    }

    [Fact]
    public async Task Disposing_the_subscription_ends_the_feed_and_later_states_are_not_kept_for_it()
    {
        ProgressSubscription<PlanningRunEvent> subscription = _hub.Subscribe(new PlanningRunId(_runGuid));
        _hub.Publish(Run(nameof(PlanningRunStatus.Running), analysed: 1));

        await subscription.DisposeAsync();
        _hub.Publish(Run(nameof(PlanningRunStatus.Running), analysed: 2));

        (await ReadSnapshotsAsync(subscription)).ShouldHaveSingleItem().ChunksAnalysed.ShouldBe(1);
    }

    [Fact]
    public void Publishing_for_a_run_nobody_watches_does_nothing()
    {
        Should.NotThrow(() => _hub.Publish(Run(nameof(PlanningRunStatus.Failed))));
    }

    [Fact]
    public async Task Draft_text_reaches_the_watcher_and_only_a_finished_snapshot_ends_the_stream()
    {
        var id = new PlanningRunId(_runGuid);
        await using ProgressSubscription<PlanningRunEvent> subscription = _hub.Subscribe(id);
        var text = new AgentTextResponse("DecomposingTasks", "TaskDecomposer", 1, 1, "Set up CI");

        _hub.Publish(Run(nameof(PlanningRunStatus.Running)));
        _hub.PublishAgentText(id, text);
        _hub.PublishAgentText(id, text with { Line = 2 });
        _hub.Publish(Run(nameof(PlanningRunStatus.Failed)));

        List<PlanningRunEvent> received = await ReadAllAsync(subscription);
        received.Select(item => item.GetType()).ShouldBe(
            [typeof(PlanningRunSnapshot), typeof(PlanningAgentText), typeof(PlanningAgentText), typeof(PlanningRunSnapshot)]);
        received[1].ShouldBe(new PlanningAgentText(id, text));
    }

    [Fact]
    public async Task Draft_text_for_another_run_is_not_delivered()
    {
        await using ProgressSubscription<PlanningRunEvent> subscription = _hub.Subscribe(new PlanningRunId(_runGuid));

        _hub.PublishAgentText(new PlanningRunId(Guid.NewGuid()), new AgentTextResponse("Analysing", "A", 1, 1, "x"));
        _hub.Publish(Run(nameof(PlanningRunStatus.Failed)));

        (await ReadAllAsync(subscription)).ShouldHaveSingleItem().ShouldBeOfType<PlanningRunSnapshot>();
    }

    [Fact]
    public async Task A_call_line_reaches_the_watcher_of_its_run_and_never_ends_the_stream()
    {
        var id = new PlanningRunId(_runGuid);
        await using ProgressSubscription<PlanningRunEvent> subscription = _hub.Subscribe(id);
        var call = new ExternalCallResponse(_runGuid, "DesigningBlueprint", "SolutionArchitect", "Solution Architect", "Learn", "Microsoft Learn", "learn_search", ExternalToolKind.Search, 1, "Running", null, "azure queues");

        _hub.PublishExternalCall(call);
        _hub.Publish(Run(nameof(PlanningRunStatus.Failed)));

        List<PlanningRunEvent> received = await ReadAllAsync(subscription);
        received.Select(item => item.GetType()).ShouldBe([typeof(PlanningExternalCall), typeof(PlanningRunSnapshot)]);
        received[0].ShouldBe(new PlanningExternalCall(call));
    }

    private PlanningRunResponse Run(string status, int analysed = 0, Guid? runId = null) =>
        new(runId ?? _runGuid, Guid.NewGuid(), status, "Analysing", analysed, 10, null, false, _now, _now, [], null, new PlanningScopeResponse("EntirePool", [], []));

    private static async Task<List<PlanningRunEvent>> ReadAllAsync(ProgressSubscription<PlanningRunEvent> subscription)
    {
        List<PlanningRunEvent> received = [];
        await foreach (PlanningRunEvent item in subscription.ReadAllAsync(TestContext.Current.CancellationToken))
        {
            received.Add(item);
        }

        return received;
    }

    private static async Task<List<PlanningRunResponse>> ReadSnapshotsAsync(ProgressSubscription<PlanningRunEvent> subscription) =>
        [.. (await ReadAllAsync(subscription)).OfType<PlanningRunSnapshot>().Select(snapshot => snapshot.Run)];
}
