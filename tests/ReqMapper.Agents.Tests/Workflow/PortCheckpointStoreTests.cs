using System.Text.Json;
using Microsoft.Agents.AI.Workflows;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Agents.Tests.TestDoubles;
using ReqMapper.Agents.Workflow;

namespace ReqMapper.Agents.Tests.Workflow;

public sealed class PortCheckpointStoreTests
{
    private static readonly PlanningRunId _run = new(Guid.Parse("55555555-5555-5555-5555-555555555555"));

    private static string Session => PortCheckpointStore.SessionOf(_run);

    private static PortCheckpointStore StoreOver(InMemoryCheckpointStore port, TimeProvider? time = null) =>
        new(port, time ?? TimeProvider.System, TestContext.Current.CancellationToken);

    [Fact]
    public async Task A_saved_checkpoint_is_read_back_with_its_payload_and_parent()
    {
        InMemoryCheckpointStore port = new();
        PortCheckpointStore store = StoreOver(port);
        JsonElement payload = JsonSerializer.SerializeToElement(new { step = 1 });

        CheckpointInfo first = await store.CreateCheckpointAsync(Session, payload);
        CheckpointInfo second = await store.CreateCheckpointAsync(Session, payload, first);

        (await store.RetrieveCheckpointAsync(Session, second)).GetProperty("step").GetInt32().ShouldBe(1);
        port.Saved[1].Record.ParentCheckpointId.ShouldBe(first.CheckpointId);
    }

    [Fact]
    public async Task The_index_holds_only_the_newest_checkpoint()
    {
        PortCheckpointStore store = StoreOver(new InMemoryCheckpointStore());
        JsonElement payload = JsonSerializer.SerializeToElement(new { });
        await store.CreateCheckpointAsync(Session, payload);
        CheckpointInfo newest = await store.CreateCheckpointAsync(Session, payload);

        IEnumerable<CheckpointInfo> index = await store.RetrieveIndexAsync(Session);

        index.ShouldHaveSingleItem().CheckpointId.ShouldBe(newest.CheckpointId);
    }

    [Fact]
    public async Task The_index_is_empty_before_any_checkpoint_exists()
    {
        (await StoreOver(new InMemoryCheckpointStore()).RetrieveIndexAsync(Session)).ShouldBeEmpty();
    }

    [Fact]
    public async Task The_time_of_a_checkpoint_comes_from_the_time_provider()
    {
        InMemoryCheckpointStore port = new();
        DateTimeOffset now = new(2030, 1, 2, 3, 4, 5, TimeSpan.Zero);

        await StoreOver(port, new FixedTimeProvider(now)).CreateCheckpointAsync(Session, JsonSerializer.SerializeToElement(new { }));

        port.Saved.ShouldHaveSingleItem().Record.CreatedAt.ShouldBe(now);
    }

    [Fact]
    public async Task Reading_an_unknown_checkpoint_fails()
    {
        await Should.ThrowAsync<KeyNotFoundException>(async () =>
            await StoreOver(new InMemoryCheckpointStore()).RetrieveCheckpointAsync(Session, new CheckpointInfo(Session, "missing")));
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
