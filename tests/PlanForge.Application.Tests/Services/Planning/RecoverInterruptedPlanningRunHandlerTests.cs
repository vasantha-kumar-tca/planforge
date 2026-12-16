using Microsoft.Extensions.Time.Testing;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Application.Contracts.Models.Planning;
using PlanForge.Application.Contracts.Repositories.Planning;
using PlanForge.Application.Services.Planning;
using PlanForge.Application.Tests.TestData;
using PlanForge.Domain.Planning;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Tests.Services.Planning;

public sealed class RecoverInterruptedPlanningRunHandlerTests
{
    private const int MaxResumeAttempts = 2;

    private readonly IPlanningRunRepository _runs = Substitute.For<IPlanningRunRepository>();
    private readonly RecordingPlanningJobScheduler _scheduler = new();
    private readonly IPlanningWorkflow _workflow = Substitute.For<IPlanningWorkflow>();
    private readonly RecoverInterruptedPlanningRunHandler _handler;

    public RecoverInterruptedPlanningRunHandlerTests()
    {
        _workflow.TopologyVersion.Returns(PlanningRunBuilder.TopologyVersion);
        _handler = new RecoverInterruptedPlanningRunHandler(
            _runs, _scheduler, _workflow, new PlanningRunSettings(PlanningRunBuilder.MapParallelism, MaxResumeAttempts), new FakeTimeProvider());
    }

    [Fact]
    public async Task A_run_with_a_checkpoint_is_resumed_from_it()
    {
        PlanningRun run = Given(PlanningRunBuilder.Running());
        _runs.HasCheckpointAsync(run.Id, Arg.Any<CancellationToken>()).Returns(true);

        Result result = await RecoverAsync(run);

        result.IsSuccess.ShouldBeTrue();
        run.ResumeAttempts.ShouldBe(1);
        _scheduler.Jobs.ShouldBe([new PlanningJob(run.Id, run.OwnerId, PlanningJobKind.Resume)]);
    }

    [Fact]
    public async Task A_run_that_never_reached_a_checkpoint_is_started_over()
    {
        PlanningRun run = Given(PlanningRunBuilder.Running());

        await RecoverAsync(run);

        _scheduler.Jobs.ShouldBe([new PlanningJob(run.Id, run.OwnerId, PlanningJobKind.Start)]);
    }

    [Fact]
    public async Task The_status_is_saved_before_the_job_is_queued()
    {
        PlanningRun run = Given(PlanningRunBuilder.Running());
        int savesWhenScheduled = -1;
        int saves = 0;
        _runs.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(_ =>
        {
            saves++;
            return Task.CompletedTask;
        });
        _scheduler.OnScheduled = () => savesWhenScheduled = saves;

        await RecoverAsync(run);

        savesWhenScheduled.ShouldBe(1);
    }

    [Fact]
    public async Task A_run_resumed_too_often_is_failed_and_not_queued()
    {
        PlanningRun run = Given(PlanningRunBuilder.Running());
        for (int attempt = 0; attempt < MaxResumeAttempts; attempt++)
        {
            run.BeginResume(MaxResumeAttempts, ProjectBuilder.Now);
        }

        Result result = await RecoverAsync(run);

        result.IsSuccess.ShouldBeTrue();
        run.Status.ShouldBe(PlanningRunStatus.Failed);
        _scheduler.Jobs.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_run_from_another_workflow_version_is_failed_as_not_resumable()
    {
        PlanningRun run = Given(PlanningRunBuilder.Running(topologyVersion: PlanningRunBuilder.TopologyVersion + 1));

        await RecoverAsync(run);

        run.Status.ShouldBe(PlanningRunStatus.Failed);
        run.Failure.ShouldNotBeNull().Code.ShouldBe(nameof(FailureCode.CheckpointNotResumable));
        await _runs.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        _scheduler.Jobs.ShouldBeEmpty();
    }

    [Fact]
    public async Task An_unknown_run_is_not_found()
    {
        Result result = await _handler.HandleAsync(
            new RecoverInterruptedPlanningRunCommand(Guid.NewGuid()), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().ShouldBe(PlanningRunErrors.RunNotFound);
    }

    private PlanningRun Given(PlanningRun run)
    {
        _runs.FindAsync(run.Id, Arg.Any<CancellationToken>()).Returns(run);
        return run;
    }

    private Task<Result> RecoverAsync(PlanningRun run) =>
        _handler.HandleAsync(new RecoverInterruptedPlanningRunCommand(run.Id.Value), TestContext.Current.CancellationToken);
}
