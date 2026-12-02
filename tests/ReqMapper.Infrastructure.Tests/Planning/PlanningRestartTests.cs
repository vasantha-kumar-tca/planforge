using ReqMapper.Application.Contracts.Models.Planning;
using ReqMapper.Domain.Documents;
using ReqMapper.Domain.Ownership;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Projects;
using ReqMapper.Infrastructure.Planning;
using ReqMapper.Infrastructure.Tests.Persistence;
using ReqMapper.Infrastructure.Tests.TestData;

namespace ReqMapper.Infrastructure.Tests.Planning;

/// <summary>A host restart in the middle of a run, with the real workflow over the real PostgreSQL stores and a fake model.</summary>
public sealed class PlanningRestartTests(PostgresDatabaseFixture database) : IClassFixture<PostgresDatabaseFixture>
{
    private const int ChunkCount = 8;
    private const int FirstCallOfTheSecondBatch = 7;

    [Fact]
    public async Task A_run_cut_off_by_a_restart_resumes_from_its_stored_checkpoint_and_asks_only_for_the_unfinished_chunks()
    {
        using CancellationTokenSource timeout = PlanningTestHost.WithTimeout(TestContext.Current.CancellationToken);
        UserId owner = TestOwners.Fresh();
        PlanningRun run = await SaveRunOfEightChunksAsync(owner, await RealTopologyVersionAsync(), timeout.Token);
        ChunkEchoChatClient beforeRestart = new() { StallFromCall = FirstCallOfTheSecondBatch };
        await using (PlanningTestHost firstProcess = new(database.ConnectionString, chatClient: beforeRestart))
        {
            using PlanningJobWorker worker = firstProcess.CreateWorker();
            await worker.StartAsync(timeout.Token);
            await firstProcess.Scheduler.ScheduleAsync(new PlanningJob(run.Id, owner, PlanningJobKind.Start), timeout.Token);
            await beforeRestart.Stalled.WaitAsync(timeout.Token);
            await worker.StopAsync(timeout.Token);
        }

        (await LoadAsync(owner, run, timeout.Token)).Status.ShouldBe(PlanningRunStatus.Running);
        ChunkEchoChatClient afterRestart = new();
        await using PlanningTestHost secondProcess = new(database.ConnectionString, chatClient: afterRestart);
        using PlanningJobWorker resumedWorker = secondProcess.CreateWorker();
        await secondProcess.CreateRecoveryService().StartAsync(timeout.Token);
        await resumedWorker.StartAsync(timeout.Token);
        PlanningRun finished = await secondProcess.WaitUntilFinishedAsync(owner, run.Id, timeout.Token);
        await resumedWorker.StopAsync(timeout.Token);

        finished.Status.ShouldBe(PlanningRunStatus.AwaitingBlueprintReview);
        finished.ResumeAttempts.ShouldBe(1);
        afterRestart.ChunksAsked.Order().ShouldBe([6, 7]);
        (await secondProcess.HasDigestAsync(owner, run.Id, timeout.Token)).ShouldBeTrue();
        (await secondProcess.HasProposedBlueprintAsync(owner, run.Id, timeout.Token)).ShouldBeTrue();
        (await secondProcess.HasCheckpointAsync(owner, run.Id, timeout.Token)).ShouldBeTrue();
    }

    [Fact]
    public async Task A_run_that_is_interrupted_again_on_every_restart_is_failed_after_three_resume_attempts()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using PlanningTestHost host = new(database.ConnectionString);
        UserId owner = TestOwners.Fresh();
        PlanningRun run = await SaveRunOfEightChunksAsync(owner, host.WorkflowTopologyVersion, ct);

        for (int restart = 1; restart <= 3; restart++)
        {
            await host.CreateRecoveryService().StartAsync(ct);

            host.DrainScheduledJobs().ShouldContain(job => job.RunId == run.Id);
            (await host.LoadRunAsync(owner, run.Id, ct)).Status.ShouldBe(PlanningRunStatus.Running);
        }

        await host.CreateRecoveryService().StartAsync(ct);

        PlanningRun stored = await host.LoadRunAsync(owner, run.Id, ct);
        stored.Status.ShouldBe(PlanningRunStatus.Failed);
        stored.ResumeAttempts.ShouldBe(3);
        host.DrainScheduledJobs().ShouldNotContain(job => job.RunId == run.Id);
    }

    private async Task<PlanningRun> LoadAsync(UserId owner, PlanningRun run, CancellationToken cancellationToken)
    {
        await using PlanningTestHost reader = new(database.ConnectionString);
        return await reader.LoadRunAsync(owner, run.Id, cancellationToken);
    }

    private async Task<int> RealTopologyVersionAsync()
    {
        await using PlanningTestHost host = new(database.ConnectionString, chatClient: new ChunkEchoChatClient());
        return host.WorkflowTopologyVersion;
    }

    private async Task<PlanningRun> SaveRunOfEightChunksAsync(UserId owner, int topologyVersion, CancellationToken cancellationToken)
    {
        Project project = await PlanningData.SaveProjectAsync(database, owner, cancellationToken);
        RequirementsDocument document = await PlanningData.SaveDocumentAsync(database, owner, project.Id, "spec.md", ChunkCount, cancellationToken);
        PlanningRun run = PlanningData.Run(owner, project.Id, topologyVersion, document.Id);
        await PlanningData.SaveAsync(database, owner, run, cancellationToken);
        return run;
    }
}
