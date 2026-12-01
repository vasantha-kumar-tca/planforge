using System.Text.Json;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Domain.Ownership;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Projects;
using ReqMapper.Infrastructure.Agents;
using ReqMapper.Infrastructure.Tests.Persistence;
using ReqMapper.Infrastructure.Tests.TestData;
using LibraryRunId = ReqMapper.Agents.Abstractions.Planning.PlanningRunId;

namespace ReqMapper.Infrastructure.Tests.Agents;

public sealed class EfPlanningCheckpointStoreTests(PostgresDatabaseFixture database) : IClassFixture<PostgresDatabaseFixture>
{
    private readonly UserId _owner = TestOwners.Fresh();

    [Fact]
    public async Task A_saved_checkpoint_is_found_by_id_and_as_the_latest_with_its_payload()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        PlanningRun run = await SaveRunAsync(ct);
        EfPlanningCheckpointStore store = StoreFor(_owner);
        WorkflowCheckpointRecord saved = Record("cp-1", null, """{"position":3}""");

        await store.SaveAsync(Library(run), saved, ct);

        WorkflowCheckpointRecord byId = (await store.FindAsync(Library(run), "cp-1", ct)).ShouldNotBeNull();
        WorkflowCheckpointRecord latest = (await store.FindLatestAsync(Library(run), ct)).ShouldNotBeNull();
        byId.Payload.GetProperty("position").GetInt32().ShouldBe(3);
        byId.ParentCheckpointId.ShouldBeNull();
        byId.CreatedAt.ShouldBe(saved.CreatedAt);
        latest.CheckpointId.ShouldBe("cp-1");
    }

    [Fact]
    public async Task Saving_a_newer_checkpoint_replaces_the_older_one()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        PlanningRun run = await SaveRunAsync(ct);
        EfPlanningCheckpointStore store = StoreFor(_owner);

        await store.SaveAsync(Library(run), Record("cp-1", null, "{}"), ct);
        await store.SaveAsync(Library(run), Record("cp-2", "cp-1", "{}"), ct);

        (await store.FindAsync(Library(run), "cp-1", ct)).ShouldBeNull();
        (await store.FindLatestAsync(Library(run), ct)).ShouldNotBeNull().CheckpointId.ShouldBe("cp-2");
    }

    [Fact]
    public async Task Saving_the_same_checkpoint_again_is_harmless()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        PlanningRun run = await SaveRunAsync(ct);
        EfPlanningCheckpointStore store = StoreFor(_owner);

        await store.SaveAsync(Library(run), Record("cp-1", null, "{}"), ct);
        await store.SaveAsync(Library(run), Record("cp-1", null, """{"again":true}"""), ct);

        (await store.FindAsync(Library(run), "cp-1", ct)).ShouldNotBeNull().Payload.GetProperty("again").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    public async Task A_run_without_a_checkpoint_has_none()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        PlanningRun run = await SaveRunAsync(ct);
        EfPlanningCheckpointStore store = StoreFor(_owner);

        (await store.FindLatestAsync(Library(run), ct)).ShouldBeNull();
        (await store.FindAsync(Library(run), "missing", ct)).ShouldBeNull();
    }

    [Fact]
    public async Task Another_owner_cannot_read_the_checkpoint()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        PlanningRun run = await SaveRunAsync(ct);
        await StoreFor(_owner).SaveAsync(Library(run), Record("cp-1", null, "{}"), ct);

        EfPlanningCheckpointStore stranger = StoreFor(TestOwners.Fresh());

        (await stranger.FindAsync(Library(run), "cp-1", ct)).ShouldBeNull();
        (await stranger.FindLatestAsync(Library(run), ct)).ShouldBeNull();
    }

    private async Task<PlanningRun> SaveRunAsync(CancellationToken ct)
    {
        Project project = await PlanningData.SaveProjectAsync(database, _owner, ct);
        PlanningRun run = PlanningData.Run(_owner, project.Id);
        await PlanningData.SaveAsync(database, _owner, run, ct);
        return run;
    }

    private EfPlanningCheckpointStore StoreFor(UserId owner) =>
        new(new OwnerContextFactory(database.ConnectionString, owner), TestOwners.CurrentUser(owner));

    private static LibraryRunId Library(PlanningRun run) => new(run.Id.Value);

    private static WorkflowCheckpointRecord Record(string id, string? parent, string payloadJson)
    {
        using JsonDocument payload = JsonDocument.Parse(payloadJson);
        return new WorkflowCheckpointRecord(id, parent, payload.RootElement.Clone(), PlanningData.Now);
    }
}
