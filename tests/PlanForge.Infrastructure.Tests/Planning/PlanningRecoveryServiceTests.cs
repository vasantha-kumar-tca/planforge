using PlanForge.Application.Contracts.Models.Planning;
using PlanForge.Domain.Documents;
using PlanForge.Domain.Ownership;
using PlanForge.Domain.Planning;
using PlanForge.Domain.Projects;
using PlanForge.Infrastructure.Tests.Persistence;
using PlanForge.Infrastructure.Tests.TestData;

namespace PlanForge.Infrastructure.Tests.Planning;

public sealed class PlanningRecoveryServiceTests(PostgresDatabaseFixture database) : IClassFixture<PostgresDatabaseFixture>
{
    [Fact]
    public async Task Runs_of_different_owners_are_queued_to_resume_or_to_start_over_depending_on_their_checkpoint()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using PlanningTestHost host = new(database.ConnectionString);
        UserId first = TestOwners.Fresh();
        UserId second = TestOwners.Fresh();
        PlanningRun withCheckpoint = await SaveRunAsync(first, ct);
        PlanningRun withoutCheckpoint = await SaveRunAsync(second, ct);
        await host.SaveCheckpointAsync(first, withCheckpoint.Id, ct);

        await host.CreateRecoveryService().StartAsync(ct);

        IReadOnlyList<PlanningJob> jobs = host.DrainScheduledJobs();
        jobs.ShouldContain(new PlanningJob(withCheckpoint.Id, first, PlanningJobKind.Resume));
        jobs.ShouldContain(new PlanningJob(withoutCheckpoint.Id, second, PlanningJobKind.Start));
        (await host.LoadRunAsync(first, withCheckpoint.Id, ct)).ResumeAttempts.ShouldBe(1);
    }

    [Fact]
    public async Task A_run_from_another_workflow_version_is_failed_and_not_queued()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using PlanningTestHost host = new(database.ConnectionString);
        host.Workflow.TopologyVersion = 2;
        UserId owner = TestOwners.Fresh();
        PlanningRun run = await SaveRunAsync(owner, ct);

        await host.CreateRecoveryService().StartAsync(ct);

        PlanningRun stored = await host.LoadRunAsync(owner, run.Id, ct);
        stored.Status.ShouldBe(PlanningRunStatus.Failed);
        stored.Failure.ShouldNotBeNull().Code.ShouldBe("CheckpointNotResumable");
        host.DrainScheduledJobs().ShouldNotContain(job => job.RunId == run.Id);
    }

    [Fact]
    public async Task A_run_resumed_too_often_is_failed_and_not_queued()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using PlanningTestHost host = new(database.ConnectionString, maxResumeAttempts: 1);
        UserId owner = TestOwners.Fresh();
        PlanningRun run = await SaveRunAsync(owner, ct);

        await host.CreateRecoveryService().StartAsync(ct);
        host.DrainScheduledJobs().ShouldContain(job => job.RunId == run.Id);
        await host.CreateRecoveryService().StartAsync(ct);

        (await host.LoadRunAsync(owner, run.Id, ct)).Status.ShouldBe(PlanningRunStatus.Failed);
        host.DrainScheduledJobs().ShouldNotContain(job => job.RunId == run.Id);
    }

    [Fact]
    public async Task Finished_runs_are_left_alone()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using PlanningTestHost host = new(database.ConnectionString);
        UserId owner = TestOwners.Fresh();
        Project project = await PlanningData.SaveProjectAsync(database, owner, ct);
        PlanningRun completed = PlanningData.Run(owner, project.Id);
        completed.CompletePlan(PlanningData.Now);
        await PlanningData.SaveAsync(database, owner, completed, ct);

        await host.CreateRecoveryService().StartAsync(ct);

        host.DrainScheduledJobs().ShouldNotContain(job => job.RunId == completed.Id);
        (await host.LoadRunAsync(owner, completed.Id, ct)).Status.ShouldBe(PlanningRunStatus.PlanReady);
    }

    [Fact]
    public async Task A_run_whose_recovery_throws_is_failed_and_the_other_runs_are_still_recovered()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        UserId brokenOwner = TestOwners.Fresh();
        UserId healthyOwner = TestOwners.Fresh();
        await using PlanningTestHost host = new(database.ConnectionString, ownerWhoseSchedulingFails: brokenOwner);
        // Recovery goes oldest first, so the broken run is met before the healthy one.
        PlanningRun broken = await SaveRunAsync(brokenOwner, PlanningData.Now.AddDays(-1), ct);
        PlanningRun healthy = await SaveRunAsync(healthyOwner, PlanningData.Now.AddDays(1), ct);

        await host.CreateRecoveryService().StartAsync(ct);

        PlanningRun failed = await host.LoadRunAsync(brokenOwner, broken.Id, ct);
        failed.Status.ShouldBe(PlanningRunStatus.Failed);
        failed.Failure.ShouldNotBeNull().Code.ShouldBe("Unexpected");
        host.DrainScheduledJobs().ShouldContain(job => job.RunId == healthy.Id);
    }

    [Fact]
    public async Task Cancellation_while_recovering_a_run_is_not_swallowed()
    {
        await using PlanningTestHost host = new(database.ConnectionString);
        UserId owner = TestOwners.Fresh();
        PlanningRun run = await SaveRunAsync(owner, TestContext.Current.CancellationToken);
        using CancellationTokenSource stopping = new();
        await stopping.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(() => host.CreateRecoveryService().StartAsync(stopping.Token));

        (await host.LoadRunAsync(owner, run.Id, TestContext.Current.CancellationToken)).Status.ShouldBe(PlanningRunStatus.Running);
    }

    private Task<PlanningRun> SaveRunAsync(UserId owner, CancellationToken cancellationToken) =>
        SaveRunAsync(owner, PlanningData.Now, cancellationToken);

    private async Task<PlanningRun> SaveRunAsync(UserId owner, DateTimeOffset startedAt, CancellationToken cancellationToken)
    {
        Project project = await PlanningData.SaveProjectAsync(database, owner, cancellationToken);
        PlanningRun run = PlanningRun.Start(owner, project.Id, [DocumentId.New()], 3, 1, startedAt).Value;
        await PlanningData.SaveAsync(database, owner, run, cancellationToken);
        return run;
    }
}
