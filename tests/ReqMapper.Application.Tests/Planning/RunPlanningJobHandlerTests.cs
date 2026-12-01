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
    private readonly RecordingPlanningProgressPublisher _published = new();
    private readonly Project _project = ProjectBuilder.Valid(durationWeeks: 9);
    private readonly PlanningRun _run;
    private readonly RunPlanningJobHandler _handler;

    public RunPlanningJobHandlerTests()
    {
        _run = PlanningRunBuilder.Running(_project.Id);
        _runs.FindAsync(_run.Id, Arg.Any<CancellationToken>()).Returns(_run);
        _projects.FindAsync(_project.Id, Arg.Any<CancellationToken>()).Returns(_project);
        _handler = new RunPlanningJobHandler(
            _runs, _projects, _workflow, PlanningRunPresenterBuilder.Create(_runs, _published), new FakeTimeProvider(), _logger);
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
    public async Task Progress_is_recorded_saved_and_published_for_every_update()
    {
        GivenUpdates(PlanningUpdates.Progress(1, 4), PlanningUpdates.Progress(2, 4));

        await RunAsync(PlanningJobKind.Start);

        _run.ChunksAnalysed.ShouldBe(2);
        _run.ChunkTotal.ShouldBe(4);
        await _runs.Received(3).SaveChangesAsync(Arg.Any<CancellationToken>());
        _published.Published.Select(run => run.ChunksAnalysed).ShouldBe([1, 2, 2]);
    }

    [Fact]
    public async Task The_digest_is_saved_the_moment_the_analysis_ends()
    {
        GivenUpdates(new RequirementsAnalysed(PlanningUpdates.Digest), new BlueprintAwaitingReview(PlanningUpdates.Blueprint));

        await RunAsync(PlanningJobKind.Start);

        Received.InOrder(() =>
        {
            _runs.AddDigest(_run.Id, PlanningUpdates.Digest);
            _runs.StoreProposedBlueprintAsync(_run.Id, PlanningUpdates.Blueprint, Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task A_digest_that_is_already_saved_is_not_saved_again()
    {
        _runs.FindDigestAsync(_run.Id, Arg.Any<CancellationToken>()).Returns(PlanningUpdates.Digest);
        GivenUpdates(new RequirementsAnalysed(PlanningUpdates.Digest), new BlueprintAwaitingReview(PlanningUpdates.Blueprint));

        await RunAsync(PlanningJobKind.Start);

        _runs.DidNotReceiveWithAnyArgs().AddDigest(default, default!);
    }

    [Fact]
    public async Task A_proposed_blueprint_is_stored_and_the_run_waits_for_the_review()
    {
        GivenUpdates(new RequirementsAnalysed(PlanningUpdates.Digest), new BlueprintAwaitingReview(PlanningUpdates.Blueprint));

        Result result = await RunAsync(PlanningJobKind.Start);

        result.IsSuccess.ShouldBeTrue();
        _run.Status.ShouldBe(PlanningRunStatus.AwaitingBlueprintReview);
        await _runs.Received(1).StoreProposedBlueprintAsync(_run.Id, PlanningUpdates.Blueprint, Arg.Any<CancellationToken>());
        _published.Published.Last().Status.ShouldBe(nameof(PlanningRunStatus.AwaitingBlueprintReview));
        await _runs.DidNotReceiveWithAnyArgs().SaveFinishedRunAsync(default, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task The_run_pauses_only_after_the_update_stream_has_ended_so_a_late_checkpoint_is_written_first()
    {
        List<string> events = [];
        _workflow.StartAsync(Arg.Any<StartPlanning>(), Arg.Any<CancellationToken>())
            .Returns(StreamThatWritesACheckpointAfterTheBlueprint(events));
        _runs.StoreProposedBlueprintAsync(_run.Id, Arg.Any<TechBlueprint>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask)
            .AndDoes(_ => events.Add("blueprint stored and run paused"));

        await RunAsync(PlanningJobKind.Start);

        events.ShouldBe(["blueprint reported", "last checkpoint written", "blueprint stored and run paused"]);
    }

    [Fact]
    public async Task An_approved_blueprint_is_stored_and_the_checkpoints_are_deleted_in_one_save()
    {
        _run.AwaitBlueprintReview(ProjectBuilder.Now);
        _run.ResumeAfterReview(ProjectBuilder.Now);
        _workflow.ResumeWithBlueprintDecisionAsync(Arg.Any<ResumePlanning>(), Arg.Any<BlueprintDecision>(), Arg.Any<CancellationToken>())
            .Returns(PlanningUpdates.Stream(
            [
                new StageProgressed(PlanningStage.ApplyingDecision, null, 0, 1),
                new BlueprintApproved(PlanningUpdates.Blueprint),
            ]));

        Result result = await RunAsync(PlanningJobKind.BlueprintDecision, new BlueprintDecision([]));

        result.IsSuccess.ShouldBeTrue();
        _run.Status.ShouldBe(PlanningRunStatus.BlueprintApproved);
        Received.InOrder(() =>
        {
            _runs.StoreApprovedBlueprintAsync(_run.Id, PlanningUpdates.Blueprint, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
            _runs.SaveFinishedRunAsync(_run.Id, Arg.Any<CancellationToken>());
        });
        _published.Published.Last().Status.ShouldBe(nameof(PlanningRunStatus.BlueprintApproved));
    }

    [Fact]
    public async Task A_decision_job_hands_the_decision_to_the_workflow()
    {
        var decision = new BlueprintDecision([new ChoiceSwap("Backend", "Go", "Go", false)]);
        BlueprintDecision? seen = null;
        _workflow.ResumeWithBlueprintDecisionAsync(
                Arg.Any<ResumePlanning>(), Arg.Do<BlueprintDecision>(request => seen = request), Arg.Any<CancellationToken>())
            .Returns(PlanningUpdates.Stream([new BlueprintApproved(PlanningUpdates.Blueprint)]));

        await RunAsync(PlanningJobKind.BlueprintDecision, decision);

        seen.ShouldBe(decision);
    }

    [Fact]
    public async Task A_decision_job_without_a_decision_fails_the_run()
    {
        await RunAsync(PlanningJobKind.BlueprintDecision);

        _run.Status.ShouldBe(PlanningRunStatus.Failed);
        _run.Failure.ShouldNotBeNull().Code.ShouldBe(nameof(FailureCode.Unexpected));
    }

    [Fact]
    public async Task A_retry_job_retries_the_failed_run_from_its_checkpoint()
    {
        _workflow.RetryFailedRunAsync(Arg.Any<ResumePlanning>(), Arg.Any<CancellationToken>())
            .Returns(PlanningUpdates.Stream([new BlueprintAwaitingReview(PlanningUpdates.Blueprint)]));

        await RunAsync(PlanningJobKind.Retry);

        _run.Status.ShouldBe(PlanningRunStatus.AwaitingBlueprintReview);
        _workflow.Received(1).RetryFailedRunAsync(
            new ResumePlanning(new LibraryRunId(_run.Id.Value), _run.MapParallelism), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_stages_after_the_analysis_change_the_stage_and_keep_the_chunk_counts()
    {
        GivenUpdates(
            PlanningUpdates.Progress(4, 4),
            new StageProgressed(PlanningStage.DesigningBlueprint, "SolutionArchitect", 0, 1));

        await RunAsync(PlanningJobKind.Start);

        _published.Published[1].Stage.ShouldBe(nameof(PlanningRunStage.DesigningBlueprint));
        _published.Published[1].ChunksAnalysed.ShouldBe(4);
    }

    [Fact]
    public async Task A_failure_the_workflow_reports_fails_the_run_and_keeps_its_checkpoints()
    {
        GivenUpdates(new RunFailed(PlanningStage.Analysing, FailureCode.LlmNotConfigured, "No model."));

        await RunAsync(PlanningJobKind.Start);

        _run.Status.ShouldBe(PlanningRunStatus.Failed);
        _run.Failure.ShouldBe(new PlanningFailure(nameof(FailureCode.LlmNotConfigured), "No model."));
        await _runs.DidNotReceiveWithAnyArgs().SaveFinishedRunAsync(default, TestContext.Current.CancellationToken);
        _published.Published.Last().Status.ShouldBe(nameof(PlanningRunStatus.Failed));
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
    public async Task A_stream_that_ends_without_a_blueprint_fails_the_run()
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
            .Returns(PlanningUpdates.Stream([new BlueprintAwaitingReview(PlanningUpdates.Blueprint)]));

        await RunAsync(PlanningJobKind.Resume);

        _run.Status.ShouldBe(PlanningRunStatus.AwaitingBlueprintReview);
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
        _run.AwaitBlueprintReview(ProjectBuilder.Now);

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

    private static async IAsyncEnumerable<PlanningUpdate> StreamThatWritesACheckpointAfterTheBlueprint(List<string> events)
    {
        events.Add("blueprint reported");
        yield return new BlueprintAwaitingReview(PlanningUpdates.Blueprint);

        await Task.Yield();
        events.Add("last checkpoint written");
    }

    private void GivenUpdates(params PlanningUpdate[] updates) =>
        _workflow.StartAsync(Arg.Any<StartPlanning>(), Arg.Any<CancellationToken>()).Returns(PlanningUpdates.Stream(updates));

    private Task<Result> RunAsync(PlanningJobKind kind, BlueprintDecision? decision = null) =>
        _handler.HandleAsync(new RunPlanningJobCommand(_run.Id.Value, kind, decision), TestContext.Current.CancellationToken);
}
