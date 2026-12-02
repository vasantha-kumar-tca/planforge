using ReqMapper.Domain.Ownership;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Projects;

namespace ReqMapper.Domain.Tests.Planning;

public sealed class PlanVersionTests
{
    private static readonly DateTimeOffset _now = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _later = _now.AddMinutes(5);
    private static readonly UserId _owner = new(Guid.Parse("8b0f8f5e-2c4a-4f53-9d3e-6a1d2b7c9e01"));
    private static readonly ProjectId _project = ProjectId.New();
    private static readonly PlanningRunId _run = PlanningRunId.New();

    [Fact]
    public void The_first_version_belongs_to_the_run_and_has_no_history()
    {
        PlanVersion first = PlanVersion.CreateFirst(_owner, _project, _run, 1, _now);

        first.Id.Value.ShouldNotBe(Guid.Empty);
        first.OwnerId.ShouldBe(_owner);
        first.ProjectId.ShouldBe(_project);
        first.RunId.ShouldBe(_run);
        first.Number.ShouldBe(1);
        first.CreatedAt.ShouldBe(_now);
        first.BasedOnVersionId.ShouldBeNull();
        first.EstimateChange.ShouldBeNull();
    }

    [Fact]
    public void The_first_version_of_a_later_run_takes_the_number_it_is_given()
    {
        PlanVersion.CreateFirst(_owner, _project, _run, 4, _now).Number.ShouldBe(4);
    }

    [Fact]
    public void A_number_below_one_or_no_owner_is_a_programmer_error()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => PlanVersion.CreateFirst(_owner, _project, _run, 0, _now));
        Should.Throw<ArgumentException>(() => PlanVersion.CreateFirst(default, _project, _run, 1, _now));
    }

    [Fact]
    public void The_next_version_counts_up_and_records_what_it_is_based_on_and_the_change()
    {
        PlanVersion first = PlanVersion.CreateFirst(_owner, _project, _run, 1, _now);
        var change = new EstimateChange("T3", 40m, 24.5m);

        PlanVersion second = first.CreateNext(change, _later);

        second.Id.ShouldNotBe(first.Id);
        second.Number.ShouldBe(2);
        second.OwnerId.ShouldBe(_owner);
        second.ProjectId.ShouldBe(_project);
        second.RunId.ShouldBe(_run);
        second.CreatedAt.ShouldBe(_later);
        second.BasedOnVersionId.ShouldBe(first.Id);
        second.EstimateChange.ShouldBe(change);
        first.Number.ShouldBe(1);
        first.EstimateChange.ShouldBeNull();
    }

    [Fact]
    public void Each_edit_makes_the_next_number()
    {
        PlanVersion first = PlanVersion.CreateFirst(_owner, _project, _run, 1, _now);

        PlanVersion third = first.CreateNext(new EstimateChange("T1", 8m, 9m), _later)
            .CreateNext(new EstimateChange("T1", 9m, 10m), _later);

        third.Number.ShouldBe(3);
    }

    [Fact]
    public void The_next_version_needs_a_change()
    {
        PlanVersion first = PlanVersion.CreateFirst(_owner, _project, _run, 1, _now);

        Should.Throw<ArgumentNullException>(() => first.CreateNext(null!, _later));
    }

    [Theory]
    [InlineData("", 1, 1)]
    [InlineData(" ", 1, 1)]
    [InlineData("T1", 0, 1)]
    [InlineData("T1", 1, 0)]
    [InlineData("T1", -1, 1)]
    [InlineData("T1", 1, -0.5)]
    public void An_estimate_change_needs_a_task_and_positive_hours(string taskId, double from, double to)
    {
        Should.Throw<ArgumentException>(() => new EstimateChange(taskId, (decimal)from, (decimal)to));
    }
}
