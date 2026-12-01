using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Domain.Documents;
using ReqMapper.Domain.Ownership;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Projects;
using ReqMapper.Infrastructure.Persistence;
using ReqMapper.Infrastructure.Persistence.Repositories;
using ReqMapper.Infrastructure.Tests.TestData;
using DomainRunId = ReqMapper.Domain.Planning.PlanningRunId;

namespace ReqMapper.Infrastructure.Tests.Persistence;

public sealed class PlanningRunRepositoryTests(PostgresDatabaseFixture database) : IClassFixture<PostgresDatabaseFixture>
{
    private readonly UserId _owner = TestOwners.Fresh();

    [Fact]
    public async Task A_run_is_read_back_with_its_snapshot_progress_and_failure()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);
        PlanningRun run = PlanningData.Run(_owner, project.Id, DocumentId.New(), DocumentId.New());
        run.RecordProgress(PlanningRunStage.Analysing, 2, 8, PlanningData.Now);
        run.Fail("Unexpected", "Planning stopped.", PlanningData.Now);
        await PlanningData.SaveAsync(database, _owner, run, ct);

        PlanningRun loaded = await FindAsync(run.Id, _owner, ct);

        loaded.ProjectId.ShouldBe(project.Id);
        loaded.DocumentIds.ShouldBe(run.DocumentIds);
        loaded.Status.ShouldBe(PlanningRunStatus.Failed);
        loaded.ChunksAnalysed.ShouldBe(2);
        loaded.ChunkTotal.ShouldBe(8);
        loaded.MapParallelism.ShouldBe(run.MapParallelism);
        loaded.TopologyVersion.ShouldBe(run.TopologyVersion);
        loaded.Failure.ShouldBe(new PlanningFailure("Unexpected", "Planning stopped."));
    }

    [Fact]
    public async Task A_run_without_failure_reads_back_without_one()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);
        PlanningRun run = PlanningData.Run(_owner, project.Id);
        await PlanningData.SaveAsync(database, _owner, run, ct);

        PlanningRun loaded = await FindAsync(run.Id, _owner, ct);

        loaded.Failure.ShouldBeNull();
        loaded.Status.ShouldBe(PlanningRunStatus.Running);
    }

    [Fact]
    public async Task Another_owner_cannot_find_the_run()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);
        PlanningRun run = PlanningData.Run(_owner, project.Id);
        await PlanningData.SaveAsync(database, _owner, run, ct);

        await using ReqMapperDbContext context = database.CreateContext(TestOwners.Fresh());
        var repository = Repository(context);

        (await repository.FindAsync(run.Id, ct)).ShouldBeNull();
        (await repository.HasRunningRunAsync(project.Id, ct)).ShouldBeFalse();
    }

    [Fact]
    public async Task Has_running_run_is_true_only_while_the_run_is_running()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);
        PlanningRun run = PlanningData.Run(_owner, project.Id);
        await PlanningData.SaveAsync(database, _owner, run, ct);
        await using ReqMapperDbContext context = database.CreateContext(_owner);
        var repository = Repository(context);

        (await repository.HasRunningRunAsync(project.Id, ct)).ShouldBeTrue();

        PlanningRun tracked = (await repository.FindAsync(run.Id, ct)).ShouldNotBeNull();
        tracked.Complete(PlanningData.Now);
        await repository.SaveChangesAsync(ct);
        (await repository.HasRunningRunAsync(project.Id, ct)).ShouldBeFalse();
    }

    [Fact]
    public async Task A_project_cannot_have_two_running_runs()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);
        await PlanningData.SaveAsync(database, _owner, PlanningData.Run(_owner, project.Id), ct);

        await using ReqMapperDbContext context = database.CreateContext(_owner);
        var repository = Repository(context);
        repository.Add(PlanningData.Run(_owner, project.Id));

        DbUpdateException exception = await Should.ThrowAsync<DbUpdateException>(() => repository.SaveChangesAsync(ct));
        exception.InnerException.ShouldBeOfType<PostgresException>().SqlState.ShouldBe(PostgresErrorCodes.UniqueViolation);
    }

    [Fact]
    public async Task Saving_a_second_running_run_reports_the_lost_race_instead_of_throwing()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);
        await PlanningData.SaveAsync(database, _owner, PlanningData.Run(_owner, project.Id), ct);

        await using ReqMapperDbContext context = database.CreateContext(_owner);
        var repository = Repository(context);
        repository.Add(PlanningData.Run(_owner, project.Id));

        (await repository.TrySaveNewRunAsync(ct)).ShouldBeFalse();
    }

    [Fact]
    public async Task Saving_a_first_running_run_succeeds()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);

        await using ReqMapperDbContext context = database.CreateContext(_owner);
        var repository = Repository(context);
        repository.Add(PlanningData.Run(_owner, project.Id));

        (await repository.TrySaveNewRunAsync(ct)).ShouldBeTrue();
    }

    [Fact]
    public async Task A_project_can_start_a_new_run_after_the_last_one_finished()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);
        PlanningRun finished = PlanningData.Run(_owner, project.Id);
        finished.Complete(PlanningData.Now);
        await PlanningData.SaveAsync(database, _owner, finished, ct);

        await PlanningData.SaveAsync(database, _owner, PlanningData.Run(_owner, project.Id), ct);

        await using ReqMapperDbContext reading = database.CreateContext(_owner);
        (await reading.PlanningRuns.CountAsync(run => run.ProjectId == project.Id, ct)).ShouldBe(2);
    }

    [Fact]
    public async Task A_digest_is_saved_with_the_run_and_read_back_whole()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);
        PlanningRun run = PlanningData.Run(_owner, project.Id);
        await PlanningData.SaveAsync(database, _owner, run, ct);

        await using (ReqMapperDbContext context = database.CreateContext(_owner))
        {
            var repository = Repository(context);
            PlanningRun tracked = (await repository.FindAsync(run.Id, ct)).ShouldNotBeNull();
            tracked.Complete(PlanningData.Now);
            repository.AddDigest(run.Id, PlanningData.Digest);
            await repository.SaveChangesAsync(ct);
        }

        await using ReqMapperDbContext reading = database.CreateContext(_owner);
        RequirementsDigest digest = (await Repository(reading).FindDigestAsync(run.Id, ct)).ShouldNotBeNull();
        digest.ChunksAnalysed.ShouldBe(5);
        digest.Capabilities.ShouldHaveSingleItem().EvidenceIds.ShouldBe([new EvidenceId(1)]);
        digest.Technologies.ShouldHaveSingleItem().Stance.ShouldBe(TechnologyStance.Mandated);
        digest.Evidence.ShouldHaveSingleItem().Location.PageNumber.ShouldBe(2);
    }

    [Fact]
    public async Task A_run_without_a_digest_has_none_and_another_owner_cannot_read_a_digest()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);
        PlanningRun run = PlanningData.Run(_owner, project.Id);
        await PlanningData.SaveAsync(database, _owner, run, ct);
        await using (ReqMapperDbContext context = database.CreateContext(_owner))
        {
            var repository = Repository(context);
            repository.AddDigest(run.Id, PlanningData.Digest);
            await repository.SaveChangesAsync(ct);
        }

        await using ReqMapperDbContext stranger = database.CreateContext(TestOwners.Fresh());
        await using ReqMapperDbContext owner = database.CreateContext(_owner);

        (await Repository(stranger).FindDigestAsync(run.Id, ct)).ShouldBeNull();
        (await Repository(owner).FindDigestAsync(DomainRunId.New(), ct)).ShouldBeNull();
    }

    [Fact]
    public async Task Saving_a_completed_run_stores_it_and_deletes_the_checkpoints_of_that_run_only()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);
        PlanningRun run = PlanningData.Run(_owner, project.Id);
        PlanningRun other = PlanningData.Run(_owner, (await PlanningData.SaveProjectAsync(database, _owner, ct)).Id);
        await PlanningData.SaveAsync(database, _owner, run, ct);
        await PlanningData.SaveAsync(database, _owner, other, ct);
        await SaveCheckpointAsync(run.Id, ct);
        await SaveCheckpointAsync(other.Id, ct);
        await using ReqMapperDbContext context = database.CreateContext(_owner);
        var repository = Repository(context);

        (await repository.HasCheckpointAsync(run.Id, ct)).ShouldBeTrue();
        PlanningRun tracked = (await repository.FindAsync(run.Id, ct)).ShouldNotBeNull();
        tracked.Complete(PlanningData.Now);
        repository.AddDigest(run.Id, PlanningData.Digest);
        await repository.SaveCompletedRunAsync(run.Id, ct);

        (await repository.HasCheckpointAsync(run.Id, ct)).ShouldBeFalse();
        (await repository.HasCheckpointAsync(other.Id, ct)).ShouldBeTrue();
        (await FindAsync(run.Id, _owner, ct)).Status.ShouldBe(PlanningRunStatus.Completed);
        (await repository.FindDigestAsync(run.Id, ct)).ShouldNotBeNull();
    }

    [Fact]
    public async Task Saving_a_completed_run_without_checkpoints_is_fine()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);
        PlanningRun run = PlanningData.Run(_owner, project.Id);
        await PlanningData.SaveAsync(database, _owner, run, ct);
        await using ReqMapperDbContext context = database.CreateContext(_owner);
        var repository = Repository(context);
        (await repository.FindAsync(run.Id, ct)).ShouldNotBeNull().Complete(PlanningData.Now);

        await repository.SaveCompletedRunAsync(run.Id, ct);

        (await FindAsync(run.Id, _owner, ct)).Status.ShouldBe(PlanningRunStatus.Completed);
    }

    [Fact]
    public async Task Deleting_a_project_deletes_its_runs_digests_and_checkpoints()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);
        PlanningRun run = PlanningData.Run(_owner, project.Id);
        await PlanningData.SaveAsync(database, _owner, run, ct);
        await SaveCheckpointAsync(run.Id, ct);
        await using (ReqMapperDbContext context = database.CreateContext(_owner))
        {
            Repository(context).AddDigest(run.Id, PlanningData.Digest);
            await context.SaveChangesAsync(ct);
        }

        await using (ReqMapperDbContext context = database.CreateContext(_owner))
        {
            await context.Projects.Where(existing => existing.Id == project.Id).ExecuteDeleteAsync(ct);
        }

        await using ReqMapperDbContext reading = database.CreateContext(_owner);
        (await reading.PlanningRuns.CountAsync(ct)).ShouldBe(0);
        (await reading.WorkflowCheckpoints.CountAsync(ct)).ShouldBe(0);
        (await Repository(reading).FindDigestAsync(run.Id, ct)).ShouldBeNull();
    }

    private async Task SaveCheckpointAsync(DomainRunId runId, CancellationToken ct)
    {
        await using ReqMapperDbContext context = database.CreateContext(_owner);
        context.WorkflowCheckpoints.Add(WorkflowCheckpoint.Create(_owner, runId, "cp-1", null, "{}", PlanningData.Now));
        await context.SaveChangesAsync(ct);
    }

    private async Task<PlanningRun> FindAsync(DomainRunId id, UserId owner, CancellationToken ct)
    {
        await using ReqMapperDbContext context = database.CreateContext(owner);
        return (await Repository(context).FindAsync(id, ct)).ShouldNotBeNull();
    }

    private static PlanningRunRepository Repository(ReqMapperDbContext context) =>
        new(context, new FakeTimeProvider(PlanningData.Now));
}
