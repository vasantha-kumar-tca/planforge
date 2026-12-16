using Microsoft.Extensions.Time.Testing;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Application.Contracts.Models.Planning;
using PlanForge.Application.Contracts.Repositories.Planning;
using PlanForge.Application.Contracts.Services.Planning;
using PlanForge.Application.Helpers.Planning;
using PlanForge.Application.Models.Planning;
using PlanForge.Application.Services.Planning;
using PlanForge.Application.Tests.TestData;
using PlanForge.Domain.Planning;
using PlanForge.Domain.Projects;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Tests.Services.Planning;

public sealed class RetryPlanningRunHandlerTests
{
    private readonly IPlanningRunRepository _runs = Substitute.For<IPlanningRunRepository>();
    private readonly IPlanningJobScheduler _scheduler = Substitute.For<IPlanningJobScheduler>();
    private readonly RecordingPlanningProgressPublisher _publisher = new();
    private readonly ProjectId _projectId = ProjectId.New();

    public RetryPlanningRunHandlerTests()
    {
        _runs.TrySaveChangesAsync(Arg.Any<CancellationToken>()).Returns(true);
    }

    [Fact]
    public async Task A_failed_run_with_a_checkpoint_goes_back_to_running_and_a_retry_job_is_queued()
    {
        PlanningRun run = GivenFailedRun(hasCheckpoint: true);

        Result<PlanningRunAccepted> result = await HandleAsync(run.Id.Value);

        result.Value.RunId.ShouldBe(run.Id.Value);
        run.Status.ShouldBe(PlanningRunStatus.Running);
        run.Failure.ShouldBeNull();
        _publisher.Published.ShouldHaveSingleItem().Status.ShouldBe(nameof(PlanningRunStatus.Running));
        await _scheduler.Received(1).ScheduleAsync(
            Arg.Is<PlanningJob>(job => job.RunId == run.Id && job.Kind == PlanningJobKind.Retry), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_run_that_has_not_failed_is_a_conflict()
    {
        PlanningRun run = Given(PlanningRunBuilder.Running(_projectId));

        Result<PlanningRunAccepted> result = await HandleAsync(run.Id.Value);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.RunNotFailed);
    }

    [Fact]
    public async Task A_run_that_needed_clarification_is_not_retried_because_the_user_starts_a_new_run()
    {
        PlanningRun run = Given(PlanningRunBuilder.NeedingClarification(_projectId));

        Result<PlanningRunAccepted> result = await HandleAsync(run.Id.Value);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.RunNotFailed);
        run.Status.ShouldBe(PlanningRunStatus.NeedsClarification);
    }

    [Fact]
    public async Task A_failed_run_without_a_checkpoint_is_not_resumable()
    {
        PlanningRun run = GivenFailedRun(hasCheckpoint: false);

        Result<PlanningRunAccepted> result = await HandleAsync(run.Id.Value);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.RunNotResumable);
        run.Status.ShouldBe(PlanningRunStatus.Failed);
    }

    [Fact]
    public async Task A_run_of_another_workflow_topology_is_not_resumable()
    {
        PlanningRun run = GivenFailedRun(hasCheckpoint: true);

        Result<PlanningRunAccepted> result = await HandleAsync(run.Id.Value, PlanningRunBuilder.TopologyVersion + 1);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.RunNotResumable);
    }

    [Fact]
    public async Task Another_running_run_in_the_project_blocks_the_retry()
    {
        PlanningRun run = GivenFailedRun(hasCheckpoint: true);
        _runs.HasRunningRunAsync(_projectId, Arg.Any<CancellationToken>()).Returns(true);

        Result<PlanningRunAccepted> result = await HandleAsync(run.Id.Value);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.RunAlreadyActive);
        run.Status.ShouldBe(PlanningRunStatus.Failed);
        await _scheduler.DidNotReceive().ScheduleAsync(Arg.Any<PlanningJob>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Losing_the_race_for_the_running_slot_is_a_conflict()
    {
        PlanningRun run = GivenFailedRun(hasCheckpoint: true);
        _runs.TrySaveChangesAsync(Arg.Any<CancellationToken>()).Returns(false);

        Result<PlanningRunAccepted> result = await HandleAsync(run.Id.Value);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.RunAlreadyActive);
        _publisher.Published.ShouldBeEmpty();
        await _scheduler.DidNotReceive().ScheduleAsync(Arg.Any<PlanningJob>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_unknown_run_is_not_found()
    {
        Result<PlanningRunAccepted> result = await HandleAsync(Guid.NewGuid());

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.RunNotFound);
    }

    private Task<Result<PlanningRunAccepted>> HandleAsync(Guid runId, int topologyVersion = PlanningRunBuilder.TopologyVersion)
    {
        IPlanningWorkflow workflow = Substitute.For<IPlanningWorkflow>();
        workflow.TopologyVersion.Returns(topologyVersion);
        RetryPlanningRunHandler handler = new(
            _runs,
            _scheduler,
            workflow,
            new PlanningRunPresenter(_runs, workflow, _publisher),
            new FakeTimeProvider(ProjectBuilder.Now));

        return handler.HandleAsync(new RetryPlanningRunCommand(_projectId.Value, runId), TestContext.Current.CancellationToken);
    }

    private PlanningRun GivenFailedRun(bool hasCheckpoint)
    {
        PlanningRun run = Given(PlanningRunBuilder.Failed(_projectId));
        _runs.HasCheckpointAsync(run.Id, Arg.Any<CancellationToken>()).Returns(hasCheckpoint);
        return run;
    }

    private PlanningRun Given(PlanningRun run)
    {
        _runs.FindAsync(run.Id, Arg.Any<CancellationToken>()).Returns(run);
        return run;
    }
}
