using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Application.Contracts.Models.Planning;
using PlanForge.Application.Contracts.Models.Plans;
using PlanForge.Domain.Ownership;
using PlanForge.Domain.Planning;
using PlanForge.Domain.Projects;
using PlanForge.Infrastructure.Planning;
using PlanForge.Infrastructure.Tests.Persistence;
using PlanForge.Infrastructure.Tests.TestData;

using DomainRunId = PlanForge.Domain.Planning.PlanningRunId;

namespace PlanForge.Infrastructure.Tests.Planning;

public sealed class PlanningJobWorkerTests(PostgresDatabaseFixture database) : IClassFixture<PostgresDatabaseFixture>
{
    private readonly UserId _owner = TestOwners.Fresh();

    [Fact]
    public async Task A_started_run_stores_its_digest_and_blueprint_and_waits_for_the_review_keeping_its_checkpoints()
    {
        await using PlanningTestHost host = new(database.ConnectionString);
        using CancellationTokenSource timeout = PlanningTestHost.WithTimeout(TestContext.Current.CancellationToken);
        PlanningRun run = await SaveRunningRunAsync(timeout.Token);
        host.Workflow.Updates =
        [
            new StageProgressed(PlanningStage.Analysing, "RequirementsAnalyst", 2, 5),
            new RequirementsAnalysed(PlanningData.Digest),
            new BlueprintAwaitingReview(PlanningData.Blueprint),
        ];
        await host.SaveCheckpointAsync(_owner, run.Id, timeout.Token);
        using PlanningJobWorker worker = host.CreateWorker();
        await worker.StartAsync(timeout.Token);

        await host.Scheduler.ScheduleAsync(new PlanningJob(run.Id, _owner, PlanningJobKind.Start), timeout.Token);
        PlanningRun finished = await host.WaitUntilFinishedAsync(_owner, run.Id, timeout.Token);
        await worker.StopAsync(timeout.Token);

        finished.Status.ShouldBe(PlanningRunStatus.AwaitingBlueprintReview);
        finished.ChunksAnalysed.ShouldBe(2);
        finished.ChunkTotal.ShouldBe(5);
        (await host.HasDigestAsync(_owner, run.Id, timeout.Token)).ShouldBeTrue();
        (await host.HasProposedBlueprintAsync(_owner, run.Id, timeout.Token)).ShouldBeTrue();
        (await host.HasCheckpointAsync(_owner, run.Id, timeout.Token)).ShouldBeTrue();
        host.Workflow.Started.ShouldHaveSingleItem().RunId.Value.ShouldBe(run.Id.Value);
    }

    [Fact]
    public async Task A_decision_job_stores_the_approval_and_plan_version_one_and_deletes_the_checkpoints()
    {
        await using PlanningTestHost host = new(database.ConnectionString);
        using CancellationTokenSource timeout = PlanningTestHost.WithTimeout(TestContext.Current.CancellationToken);
        PlanningRun run = await SaveRunAwaitingReviewThenResumedAsync(host, timeout.Token);
        host.Workflow.Updates = [new BlueprintApproved(PlanningData.Blueprint), new PlanProposed(PlanningData.Proposal)];
        using PlanningJobWorker worker = host.CreateWorker();
        await worker.StartAsync(timeout.Token);
        var decision = new BlueprintDecision([]);

        await host.Scheduler.ScheduleAsync(new PlanningJob(run.Id, _owner, PlanningJobKind.BlueprintDecision, decision), timeout.Token);
        PlanningRun finished = await host.WaitUntilFinishedAsync(_owner, run.Id, timeout.Token);
        await host.WaitUntilCheckpointsDeletedAsync(_owner, run.Id, timeout.Token);
        await worker.StopAsync(timeout.Token);

        finished.Status.ShouldBe(PlanningRunStatus.PlanReady);
        host.Workflow.Decided.ShouldHaveSingleItem().Decision.ShouldBe(decision);
        (await host.HasApprovedBlueprintAsync(_owner, run.Id, timeout.Token)).ShouldBeTrue();
        StoredPlanVersion version = (await host.FindLatestPlanVersionAsync(_owner, run.ProjectId, timeout.Token)).ShouldNotBeNull();
        version.Version.Number.ShouldBe(1);
        version.Version.RunId.ShouldBe(run.Id);
        version.Content.Tasks.ShouldHaveSingleItem().TaskId.ShouldBe("T1");
    }

    [Fact]
    public async Task A_resume_job_continues_the_run_from_its_checkpoint()
    {
        await using PlanningTestHost host = new(database.ConnectionString);
        using CancellationTokenSource timeout = PlanningTestHost.WithTimeout(TestContext.Current.CancellationToken);
        PlanningRun run = await SaveRunningRunAsync(timeout.Token);
        host.Workflow.Updates = [new RequirementsAnalysed(PlanningData.Digest), new BlueprintAwaitingReview(PlanningData.Blueprint)];
        using PlanningJobWorker worker = host.CreateWorker();
        await worker.StartAsync(timeout.Token);

        await host.Scheduler.ScheduleAsync(new PlanningJob(run.Id, _owner, PlanningJobKind.Resume), timeout.Token);
        PlanningRun finished = await host.WaitUntilFinishedAsync(_owner, run.Id, timeout.Token);
        await worker.StopAsync(timeout.Token);

        finished.Status.ShouldBe(PlanningRunStatus.AwaitingBlueprintReview);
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
        host.Workflow.Updates = [new RequirementsAnalysed(PlanningData.Digest), new BlueprintAwaitingReview(PlanningData.Blueprint)];
        using PlanningJobWorker worker = host.CreateWorker();
        await worker.StartAsync(timeout.Token);

        await host.Scheduler.ScheduleAsync(new PlanningJob(DomainRunId.New(), _owner, PlanningJobKind.Start), timeout.Token);
        await host.Scheduler.ScheduleAsync(new PlanningJob(run.Id, _owner, PlanningJobKind.Start), timeout.Token);
        PlanningRun finished = await host.WaitUntilFinishedAsync(_owner, run.Id, timeout.Token);
        await worker.StopAsync(timeout.Token);

        finished.Status.ShouldBe(PlanningRunStatus.AwaitingBlueprintReview);
    }

    private async Task<PlanningRun> SaveRunAwaitingReviewThenResumedAsync(PlanningTestHost host, CancellationToken cancellationToken)
    {
        PlanningRun run = await SaveRunningRunAsync(cancellationToken);
        await host.StoreProposedBlueprintAsync(_owner, run.Id, PlanningData.Blueprint, cancellationToken);
        await host.SaveCheckpointAsync(_owner, run.Id, cancellationToken);
        return run;
    }

    private async Task<PlanningRun> SaveRunningRunAsync(CancellationToken cancellationToken)
    {
        Project project = await PlanningData.SaveProjectAsync(database, _owner, cancellationToken);
        PlanningRun run = PlanningData.Run(_owner, project.Id);
        await PlanningData.SaveAsync(database, _owner, run, cancellationToken);
        return run;
    }
}
