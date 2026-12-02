using System.Threading.Channels;
using ReqMapper.Application.Contracts.Models.Planning;
using ReqMapper.Application.Contracts.Models.Progress;
using ReqMapper.Application.Contracts.Repositories.Planning;
using ReqMapper.Application.Contracts.Services.Planning;
using ReqMapper.Application.Models.Planning;
using ReqMapper.Application.Services.Planning;
using ReqMapper.Application.Tests.TestData;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Projects;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Tests.Services.Planning;

public sealed class WatchPlanningRunHandlerTests
{
    private readonly IPlanningRunRepository _runs = Substitute.For<IPlanningRunRepository>();
    private readonly IPlanningProgressFeed _feed = Substitute.For<IPlanningProgressFeed>();
    private readonly Channel<PlanningRunResponse> _channel = Channel.CreateUnbounded<PlanningRunResponse>();
    private readonly ProjectId _projectId = ProjectId.New();
    private int _released;

    public WatchPlanningRunHandlerTests()
    {
        _feed.Subscribe(Arg.Any<PlanningRunId>()).Returns(new ProgressSubscription<PlanningRunResponse>(
            _channel.Reader,
            () =>
            {
                _released++;
                return ValueTask.CompletedTask;
            }));
    }

    [Fact]
    public async Task The_first_event_is_the_saved_state_of_the_run()
    {
        PlanningRun run = Given(PlanningRunBuilder.Running(_projectId));
        run.RecordProgress(PlanningRunStage.Analysing, 1, 4, ProjectBuilder.Now);
        Result<IAsyncEnumerable<PlanningRunResponse>> result = await HandleAsync(run);
        _channel.Writer.Complete();

        List<PlanningRunResponse> events = await ReadAllAsync(result.Value);

        PlanningRunResponse first = events.First();
        first.Status.ShouldBe(nameof(PlanningRunStatus.Running));
        first.ChunksAnalysed.ShouldBe(1);
    }

    [Fact]
    public async Task Later_states_follow_and_the_stream_ends_when_the_run_stops_running()
    {
        PlanningRun run = Given(PlanningRunBuilder.Running(_projectId));
        Result<IAsyncEnumerable<PlanningRunResponse>> result = await HandleAsync(run);
        run.AwaitBlueprintReview(ProjectBuilder.Now.AddMinutes(1));
        _channel.Writer.TryWrite(await ViewAsync(run));
        _channel.Writer.TryWrite(await ViewAsync(run));

        List<PlanningRunResponse> events = await ReadAllAsync(result.Value);

        events.Select(item => item.Status).ShouldBe([nameof(PlanningRunStatus.Running), nameof(PlanningRunStatus.AwaitingBlueprintReview)]);
        _released.ShouldBe(1);
    }

    [Fact]
    public async Task A_state_older_than_the_snapshot_is_dropped()
    {
        PlanningRun run = Given(PlanningRunBuilder.Running(_projectId));
        PlanningRunResponse older = await ViewAsync(run);
        run.RecordProgress(PlanningRunStage.Analysing, 2, 4, ProjectBuilder.Now.AddMinutes(1));
        Result<IAsyncEnumerable<PlanningRunResponse>> result = await HandleAsync(run);
        _channel.Writer.TryWrite(older);
        _channel.Writer.Complete();

        List<PlanningRunResponse> events = await ReadAllAsync(result.Value);

        events.ShouldHaveSingleItem().ChunksAnalysed.ShouldBe(2);
    }

    [Fact]
    public async Task A_run_that_already_stopped_gives_its_state_and_ends_at_once()
    {
        PlanningRun run = Given(PlanningRunBuilder.AwaitingReview(_projectId));
        Result<IAsyncEnumerable<PlanningRunResponse>> result = await HandleAsync(run);

        List<PlanningRunResponse> events = await ReadAllAsync(result.Value);

        events.ShouldHaveSingleItem().Status.ShouldBe(nameof(PlanningRunStatus.AwaitingBlueprintReview));
        _released.ShouldBe(1);
    }

    [Fact]
    public async Task An_unknown_run_gives_no_stream_and_releases_the_subscription()
    {
        Result<IAsyncEnumerable<PlanningRunResponse>> result = await new WatchPlanningRunHandler(
            _runs, _feed, PlanningRunPresenterBuilder.Create(_runs)).HandleAsync(
                new WatchPlanningRunQuery(_projectId.Value, Guid.NewGuid()), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.RunNotFound);
        _released.ShouldBe(1);
    }

    [Fact]
    public async Task An_empty_run_id_gives_no_stream_and_no_subscription()
    {
        Result<IAsyncEnumerable<PlanningRunResponse>> result = await new WatchPlanningRunHandler(
            _runs, _feed, PlanningRunPresenterBuilder.Create(_runs)).HandleAsync(
                new WatchPlanningRunQuery(_projectId.Value, Guid.Empty), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.RunNotFound);
        _feed.DidNotReceive().Subscribe(Arg.Any<PlanningRunId>());
    }

    private Task<Result<IAsyncEnumerable<PlanningRunResponse>>> HandleAsync(PlanningRun run) =>
        new WatchPlanningRunHandler(_runs, _feed, PlanningRunPresenterBuilder.Create(_runs)).HandleAsync(
            new WatchPlanningRunQuery(_projectId.Value, run.Id.Value), TestContext.Current.CancellationToken);

    private Task<PlanningRunResponse> ViewAsync(PlanningRun run) =>
        PlanningRunPresenterBuilder.Create(_runs).ViewAsync(run, TestContext.Current.CancellationToken);

    private PlanningRun Given(PlanningRun run)
    {
        _runs.FindAsync(run.Id, Arg.Any<CancellationToken>()).Returns(run);
        return run;
    }

    private static async Task<List<PlanningRunResponse>> ReadAllAsync(IAsyncEnumerable<PlanningRunResponse> stream)
    {
        List<PlanningRunResponse> events = [];
        await foreach (PlanningRunResponse item in stream.WithCancellation(TestContext.Current.CancellationToken))
        {
            events.Add(item);
        }

        return events;
    }
}
