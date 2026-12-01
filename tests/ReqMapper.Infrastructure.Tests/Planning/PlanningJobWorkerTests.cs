using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Application.Planning;
using ReqMapper.Domain.Ownership;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Projects;
using ReqMapper.Infrastructure.Planning;
using ReqMapper.Infrastructure.Tests.Persistence;
using ReqMapper.Infrastructure.Tests.TestData;
using DomainRunId = ReqMapper.Domain.Planning.PlanningRunId;

namespace ReqMapper.Infrastructure.Tests.Planning;

public sealed class PlanningJobWorkerTests(PostgresDatabaseFixture database) : IClassFixture<PostgresDatabaseFixture>
{
    private readonly UserId _owner = TestOwners.Fresh();

    [Fact]
    public async Task A_started_run_is_analysed_completed_with_its_digest_and_its_checkpoints_are_deleted()
    {
        await using PlanningTestHost host = new(database.ConnectionString);
        using CancellationTokenSource timeout = PlanningTestHost.WithTimeout(TestContext.Current.CancellationToken);
        PlanningRun run = await SaveRunningRunAsync(timeout.Token);
        host.Workflow.Updates =
        [
            new StageProgressed(PlanningStage.Analysing, "RequirementsAnalyst", 2, 5),
            new RequirementsAnalysed(PlanningData.Digest),
        ];
        using PlanningJobWorker worker = host.CreateWorker();
        await worker.StartAsync(timeout.Token);

        await host.Scheduler.ScheduleAsync(new PlanningJob(run.Id, _owner, PlanningJobKind.Start), timeout.Token);
        PlanningRun finished = await host.WaitUntilFinishedAsync(_owner, run.Id, timeout.Token);
        await worker.StopAsync(timeout.Token);

        finished.Status.ShouldBe(PlanningRunStatus.Completed);
        finished.ChunksAnalysed.ShouldBe(2);
        finished.ChunkTotal.ShouldBe(5);
        (await host.HasDigestAsync(_owner, run.Id, timeout.Token)).ShouldBeTrue();
        (await host.HasCheckpointAsync(_owner, run.Id, timeout.Token)).ShouldBeFalse();
        host.Workflow.Started.ShouldHaveSingleItem().RunId.Value.ShouldBe(run.Id.Value);
    }

    [Fact]
    public async Task A_resume_job_continues_the_run_from_its_checkpoint()
    {
        await using PlanningTestHost host = new(database.ConnectionString);
        using CancellationTokenSource timeout = PlanningTestHost.WithTimeout(TestContext.Current.CancellationToken);
        PlanningRun run = await SaveRunningRunAsync(timeout.Token);
        host.Workflow.Updates = [new RequirementsAnalysed(PlanningData.Digest)];
        using PlanningJobWorker worker = host.CreateWorker();
        await worker.StartAsync(timeout.Token);

        await host.Scheduler.ScheduleAsync(new PlanningJob(run.Id, _owner, PlanningJobKind.Resume), timeout.Token);
        PlanningRun finished = await host.WaitUntilFinishedAsync(_owner, run.Id, timeout.Token);
        await worker.StopAsync(timeout.Token);

        finished.Status.ShouldBe(PlanningRunStatus.Completed);
        host.Workflow.Started.ShouldBeEmpty();
        host.Workflow.Resumed.ShouldHaveSingleItem().RunId.Value.ShouldBe(run.Id.Value);
    }

    [Fact]
    public async Task A_failure_reported_by_the_workflow_fails_the_run_and_keeps_its_checkpoint()
    {
        await using PlanningTestHost host = new(database.ConnectionString);
        using CancellationTokenSource timeout = PlanningTestHost.WithTimeout(TestContext.Current.CancellationToken);
        PlanningRun run = await SaveRunningRunAsync(timeout.Token);
        await host.SaveCheckpointAsync(_owner, run.Id, timeout.Token);
        host.Workflow.Updates = [new RunFailed(PlanningStage.Analysing, FailureCode.ChunksNotAnalysed, "Two chunks failed.")];
        using PlanningJobWorker worker = host.CreateWorker();
        await worker.StartAsync(timeout.Token);

        await host.Scheduler.ScheduleAsync(new PlanningJob(run.Id, _owner, PlanningJobKind.Start), timeout.Token);
        PlanningRun finished = await host.WaitUntilFinishedAsync(_owner, run.Id, timeout.Token);
        await worker.StopAsync(timeout.Token);

        finished.Status.ShouldBe(PlanningRunStatus.Failed);
        finished.Failure.ShouldBe(new PlanningFailure("ChunksNotAnalysed", "Two chunks failed."));
        (await host.HasCheckpointAsync(_owner, run.Id, timeout.Token)).ShouldBeTrue();
    }

    [Fact]
    public async Task A_job_for_a_missing_run_does_not_stop_the_worker_from_running_the_next_job()
    {
        await using PlanningTestHost host = new(database.ConnectionString);
        using CancellationTokenSource timeout = PlanningTestHost.WithTimeout(TestContext.Current.CancellationToken);
        PlanningRun run = await SaveRunningRunAsync(timeout.Token);
        host.Workflow.Updates = [new RequirementsAnalysed(PlanningData.Digest)];
        using PlanningJobWorker worker = host.CreateWorker();
        await worker.StartAsync(timeout.Token);

        await host.Scheduler.ScheduleAsync(new PlanningJob(DomainRunId.New(), _owner, PlanningJobKind.Start), timeout.Token);
        await host.Scheduler.ScheduleAsync(new PlanningJob(run.Id, _owner, PlanningJobKind.Start), timeout.Token);
        PlanningRun finished = await host.WaitUntilFinishedAsync(_owner, run.Id, timeout.Token);
        await worker.StopAsync(timeout.Token);

        finished.Status.ShouldBe(PlanningRunStatus.Completed);
    }

    private async Task<PlanningRun> SaveRunningRunAsync(CancellationToken cancellationToken)
    {
        Project project = await PlanningData.SaveProjectAsync(database, _owner, cancellationToken);
        PlanningRun run = PlanningData.Run(_owner, project.Id);
        await PlanningData.SaveAsync(database, _owner, run, cancellationToken);
        return run;
    }
}
