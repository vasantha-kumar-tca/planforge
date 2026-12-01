using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Application.Planning;
using ReqMapper.Application.Planning.RunPlanningJob;
using ReqMapper.Application.Projects;
using ReqMapper.Application.Tests.TestData;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Projects;
using ReqMapper.Domain.Results;
using LibraryRunId = ReqMapper.Agents.Abstractions.Planning.PlanningRunId;

namespace ReqMapper.Application.Tests.Planning;

public sealed class RunPlanningJobHandlerTests
{
    private readonly IPlanningRunRepository _runs = Substitute.For<IPlanningRunRepository>();
    private readonly IProjectRepository _projects = Substitute.For<IProjectRepository>();
    private readonly IPlanningWorkflow _workflow = Substitute.For<IPlanningWorkflow>();
    private readonly RecordingLogger<RunPlanningJobHandler> _logger = new();
    private readonly Project _project = ProjectBuilder.Valid(durationWeeks: 9);
    private readonly PlanningRun _run;
    private readonly RunPlanningJobHandler _handler;

    public RunPlanningJobHandlerTests()
    {
        _run = PlanningRunBuilder.Running(_project.Id);
        _runs.FindAsync(_run.Id, Arg.Any<CancellationToken>()).Returns(_run);
        _projects.FindAsync(_project.Id, Arg.Any<CancellationToken>()).Returns(_project);
        _handler = new RunPlanningJobHandler(_runs, _projects, _workflow, new FakeTimeProvider(), _logger);
    }

    [Fact]
    public async Task A_start_job_hands_the_run_snapshot_to_the_workflow()
    {
        StartPlanning? seen = null;
        _workflow.StartAsync(Arg.Do<StartPlanning>(request => seen = request), Arg.Any<CancellationToken>())
            .Returns(PlanningUpdates.Stream([PlanningUpdates.Progress(1, 2)]));

        await RunAsync(PlanningJobKind.Start);

        seen.ShouldNotBeNull();
        seen.RunId.Value.ShouldBe(_run.Id.Value);
        seen.Project.ProjectId.ShouldBe(_project.Id.Value);
        seen.Project.DocumentIds.ShouldBe(_run.DocumentIds.Select(id => id.Value));
        seen.ProjectWeeks.ShouldBe(9);
        seen.MapParallelism.ShouldBe(_run.MapParallelism);
    }

    [Fact]
    public async Task Progress_is_recorded_and_saved_for_every_update()
    {
        GivenUpdates(PlanningUpdates.Progress(1, 4), PlanningUpdates.Progress(2, 4));

        await RunAsync(PlanningJobKind.Start);

        _run.ChunksAnalysed.ShouldBe(2);
        _run.ChunkTotal.ShouldBe(4);
        await _runs.Received(3).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_finished_analysis_completes_the_run_stores_the_digest_and_deletes_the_checkpoints()
    {
        GivenUpdates(new RequirementsAnalysed(PlanningUpdates.Digest));

        Result result = await RunAsync(PlanningJobKind.Start);

        result.IsSuccess.ShouldBeTrue();
        _run.Status.ShouldBe(PlanningRunStatus.Completed);
        Received.InOrder(() =>
        {
            _runs.AddDigest(_run.Id, PlanningUpdates.Digest);
            _runs.SaveCompletedRunAsync(_run.Id, Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task The_run_is_completed_only_after_the_update_stream_has_ended_so_a_late_checkpoint_is_removed_too()
    {
        List<string> events = [];
        _workflow.StartAsync(Arg.Any<StartPlanning>(), Arg.Any<CancellationToken>())
            .Returns(StreamThatWritesACheckpointAfterTheResult(events));
        _runs.SaveCompletedRunAsync(_run.Id, Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask)
            .AndDoes(_ => events.Add("run completed and checkpoints deleted"));

        await RunAsync(PlanningJobKind.Start);

        events.ShouldBe(["result reported", "last checkpoint written", "run completed and checkpoints deleted"]);
    }

    [Fact]
    public async Task A_failure_the_workflow_reports_fails_the_run_and_keeps_its_checkpoints()
    {
        GivenUpdates(new RunFailed(PlanningStage.Analysing, FailureCode.LlmNotConfigured, "No model."));

        await RunAsync(PlanningJobKind.Start);

        _run.Status.ShouldBe(PlanningRunStatus.Failed);
        _run.Failure.ShouldBe(new PlanningFailure(nameof(FailureCode.LlmNotConfigured), "No model."));
        await _runs.DidNotReceiveWithAnyArgs().SaveCompletedRunAsync(default, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task An_unexpected_exception_fails_the_run_with_a_user_message_and_logs_the_detail()
    {
        _workflow.StartAsync(Arg.Any<StartPlanning>(), Arg.Any<CancellationToken>())
            .Returns(PlanningUpdates.Stream([PlanningUpdates.Progress(1, 2)], new InvalidOperationException("secret detail")));

        Result result = await RunAsync(PlanningJobKind.Start);

        result.IsSuccess.ShouldBeTrue();
        _run.Status.ShouldBe(PlanningRunStatus.Failed);
        PlanningFailure failure = _run.Failure.ShouldNotBeNull();
        failure.Code.ShouldBe(nameof(FailureCode.Unexpected));
        failure.Message.ShouldNotContain("secret detail");
        _logger.Entries.ShouldContain(entry => entry.Level == LogLevel.Error);
    }

    [Fact]
    public async Task A_stream_that_ends_without_a_result_fails_the_run()
    {
        GivenUpdates(PlanningUpdates.Progress(1, 2));

        await RunAsync(PlanningJobKind.Start);

        _run.Status.ShouldBe(PlanningRunStatus.Failed);
        _run.Failure.ShouldNotBeNull().Code.ShouldBe(nameof(FailureCode.Unexpected));
    }

    [Fact]
    public async Task A_resume_job_resumes_the_workflow_without_loading_the_project()
    {
        _workflow.ResumeAfterInterruptionAsync(Arg.Any<ResumePlanning>(), Arg.Any<CancellationToken>())
            .Returns(PlanningUpdates.Stream([new RequirementsAnalysed(PlanningUpdates.Digest)]));

        await RunAsync(PlanningJobKind.Resume);

        _run.Status.ShouldBe(PlanningRunStatus.Completed);
        _workflow.Received(1).ResumeAfterInterruptionAsync(
            new ResumePlanning(new LibraryRunId(_run.Id.Value), _run.MapParallelism), Arg.Any<CancellationToken>());
        await _projects.DidNotReceiveWithAnyArgs().FindAsync(default, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Cancellation_propagates_and_leaves_the_run_running()
    {
        using var source = new CancellationTokenSource();
        await source.CancelAsync();
        _workflow.StartAsync(Arg.Any<StartPlanning>(), Arg.Any<CancellationToken>())
            .Returns(PlanningUpdates.Stream([PlanningUpdates.Progress(1, 2)]));

        await Should.ThrowAsync<OperationCanceledException>(() =>
            _handler.HandleAsync(new RunPlanningJobCommand(_run.Id.Value, PlanningJobKind.Start), source.Token));

        _run.Status.ShouldBe(PlanningRunStatus.Running);
    }

    [Fact]
    public async Task A_run_that_is_not_running_is_not_run_again()
    {
        _run.Complete(ProjectBuilder.Now);

        Result result = await RunAsync(PlanningJobKind.Start);

        result.Errors.ShouldHaveSingleItem().Type.ShouldBe(ErrorType.Conflict);
        _workflow.DidNotReceiveWithAnyArgs().StartAsync(default!, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task An_unknown_run_is_not_found()
    {
        Result result = await _handler.HandleAsync(
            new RunPlanningJobCommand(Guid.NewGuid(), PlanningJobKind.Start), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.RunNotFound);
    }

    private static async IAsyncEnumerable<PlanningUpdate> StreamThatWritesACheckpointAfterTheResult(List<string> events)
    {
        events.Add("result reported");
        yield return new RequirementsAnalysed(PlanningUpdates.Digest);

        await Task.Yield();
        events.Add("last checkpoint written");
    }

    private void GivenUpdates(params PlanningUpdate[] updates) =>
        _workflow.StartAsync(Arg.Any<StartPlanning>(), Arg.Any<CancellationToken>()).Returns(PlanningUpdates.Stream(updates));

    private Task<Result> RunAsync(PlanningJobKind kind) =>
        _handler.HandleAsync(new RunPlanningJobCommand(_run.Id.Value, kind), TestContext.Current.CancellationToken);
}
