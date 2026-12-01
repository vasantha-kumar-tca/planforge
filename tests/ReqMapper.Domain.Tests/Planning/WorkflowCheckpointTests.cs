using ReqMapper.Domain.Ownership;
using ReqMapper.Domain.Planning;

namespace ReqMapper.Domain.Tests.Planning;

public sealed class WorkflowCheckpointTests
{
    private static readonly DateTimeOffset _now = new(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);
    private static readonly UserId _owner = new(Guid.Parse("8b0f8f5e-2c4a-4f53-9d3e-6a1d2b7c9e01"));
    private static readonly PlanningRunId _run = PlanningRunId.New();

    [Fact]
    public void A_checkpoint_keeps_what_it_was_given()
    {
        WorkflowCheckpoint checkpoint = WorkflowCheckpoint.Create(_owner, _run, "cp-2", "cp-1", "{\"a\":1}", _now);

        checkpoint.OwnerId.ShouldBe(_owner);
        checkpoint.RunId.ShouldBe(_run);
        checkpoint.CheckpointId.ShouldBe("cp-2");
        checkpoint.ParentCheckpointId.ShouldBe("cp-1");
        checkpoint.Payload.ShouldBe("{\"a\":1}");
        checkpoint.CreatedAt.ShouldBe(_now);
    }

    [Fact]
    public void The_first_checkpoint_has_no_parent()
    {
        WorkflowCheckpoint.Create(_owner, _run, "cp-1", null, "{}", _now).ParentCheckpointId.ShouldBeNull();
    }

    [Fact]
    public void An_identifier_at_the_limit_is_accepted_and_one_more_character_is_refused()
    {
        WorkflowCheckpoint.Create(_owner, _run, new string('c', PlanningRunLimits.MaxCheckpointIdLength), null, "{}", _now);

        Should.Throw<ArgumentOutOfRangeException>(() =>
            WorkflowCheckpoint.Create(_owner, _run, new string('c', PlanningRunLimits.MaxCheckpointIdLength + 1), null, "{}", _now));
        Should.Throw<ArgumentOutOfRangeException>(() =>
            WorkflowCheckpoint.Create(_owner, _run, "cp", new string('c', PlanningRunLimits.MaxCheckpointIdLength + 1), "{}", _now));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void An_empty_identifier_or_payload_is_refused(string text)
    {
        Should.Throw<ArgumentException>(() => WorkflowCheckpoint.Create(_owner, _run, text, null, "{}", _now));
        Should.Throw<ArgumentException>(() => WorkflowCheckpoint.Create(_owner, _run, "cp", null, text, _now));
    }

    [Fact]
    public void A_checkpoint_needs_an_owner()
    {
        Should.Throw<ArgumentException>(() => WorkflowCheckpoint.Create(default, _run, "cp", null, "{}", _now));
    }
}
