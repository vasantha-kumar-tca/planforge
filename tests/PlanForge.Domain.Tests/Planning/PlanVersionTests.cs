using PlanForge.Domain.Ownership;
using PlanForge.Domain.Planning;
using PlanForge.Domain.Projects;

namespace PlanForge.Domain.Tests.Planning;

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

    [Fact]
    public void A_version_made_by_pins_counts_up_and_records_the_pin_changes_and_the_suggestion()
    {
        PlanVersion first = PlanVersion.CreateFirst(_owner, _project, _run, 1, _now);
        Guid asha = Guid.NewGuid();
        Guid ben = Guid.NewGuid();
        PinChange[] changes = [new("T1", null, asha), new("T2", asha, ben)];

        PlanVersion second = first.CreateNextWithPins(changes, "SG1", _later);

        second.Number.ShouldBe(2);
        second.CreatedAt.ShouldBe(_later);
        second.BasedOnVersionId.ShouldBe(first.Id);
        second.PinChanges.ShouldBe(changes);
        second.AppliedSuggestionId.ShouldBe("SG1");
        second.EstimateChange.ShouldBeNull();
        first.PinChanges.ShouldBeNull();
    }

    [Fact]
    public void A_version_made_by_one_pin_has_no_suggestion()
    {
        PlanVersion first = PlanVersion.CreateFirst(_owner, _project, _run, 1, _now);

        PlanVersion second = first.CreateNextWithPins([new PinChange("T1", null, Guid.NewGuid())], null, _later);

        second.AppliedSuggestionId.ShouldBeNull();
    }

    [Fact]
    public void A_version_made_by_pins_needs_at_least_one_change()
    {
        PlanVersion first = PlanVersion.CreateFirst(_owner, _project, _run, 1, _now);

        Should.Throw<ArgumentException>(() => first.CreateNextWithPins([], null, _later));
        Should.Throw<ArgumentNullException>(() => first.CreateNextWithPins(null!, null, _later));
    }

    [Fact]
    public void A_pin_change_keeps_the_task_and_both_people()
    {
        Guid from = Guid.NewGuid();
        Guid to = Guid.NewGuid();

        var change = new PinChange("T3", from, to);

        change.TaskId.ShouldBe("T3");
        change.FromMemberId.ShouldBe(from);
        change.ToMemberId.ShouldBe(to);
    }

    [Fact]
    public void A_pin_change_may_pin_or_unpin()
    {
        Guid member = Guid.NewGuid();

        new PinChange("T3", null, member).FromMemberId.ShouldBeNull();
        new PinChange("T3", member, null).ToMemberId.ShouldBeNull();
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void A_pin_change_needs_a_task(string taskId)
    {
        Should.Throw<ArgumentException>(() => new PinChange(taskId, null, Guid.NewGuid()));
    }

    [Fact]
    public void A_pin_change_must_change_who_the_task_is_pinned_to()
    {
        Guid member = Guid.NewGuid();

        Should.Throw<ArgumentException>(() => new PinChange("T3", member, member));
        Should.Throw<ArgumentException>(() => new PinChange("T3", null, null));
    }

    [Fact]
    public void Each_kind_of_version_reports_what_made_it()
    {
        PlanVersion first = PlanVersion.CreateFirst(_owner, _project, _run, 1, _now);
        PlanVersion estimate = first.CreateNext(new EstimateChange("T1", 8m, 9m), _later);
        PlanVersion pin = estimate.CreateNextWithPins([new PinChange("T1", null, Guid.NewGuid())], null, _later);
        PlanVersion suggestion = pin.CreateNextWithPins([new PinChange("T2", null, Guid.NewGuid())], "SG1", _later);
        PlanVersion restore = suggestion.CreateRestoredFrom(first, _later);

        first.Origin.ShouldBe(PlanVersionOrigin.PlanningRun);
        estimate.Origin.ShouldBe(PlanVersionOrigin.EstimateEdit);
        pin.Origin.ShouldBe(PlanVersionOrigin.PinChange);
        suggestion.Origin.ShouldBe(PlanVersionOrigin.AppliedSuggestion);
        restore.Origin.ShouldBe(PlanVersionOrigin.Restore);
    }

    [Fact]
    public void A_restored_version_counts_up_and_remembers_the_version_it_copied()
    {
        PlanVersion first = PlanVersion.CreateFirst(_owner, _project, _run, 1, _now);
        PlanVersion second = first.CreateNext(new EstimateChange("T1", 8m, 9m), _now);
        PlanVersion third = second.CreateNext(new EstimateChange("T1", 9m, 10m), _now);

        PlanVersion fourth = third.CreateRestoredFrom(first, _later);

        fourth.Id.ShouldNotBe(third.Id);
        fourth.Number.ShouldBe(4);
        fourth.OwnerId.ShouldBe(_owner);
        fourth.ProjectId.ShouldBe(_project);
        fourth.RunId.ShouldBe(_run);
        fourth.CreatedAt.ShouldBe(_later);
        fourth.BasedOnVersionId.ShouldBe(third.Id);
        fourth.RestoredFrom.ShouldBe(new RestoredFrom(first.Id, 1));
        fourth.EstimateChange.ShouldBeNull();
        fourth.PinChanges.ShouldBeNull();
        third.RestoredFrom.ShouldBeNull();
    }

    [Fact]
    public void A_version_cannot_be_restored_onto_itself()
    {
        PlanVersion first = PlanVersion.CreateFirst(_owner, _project, _run, 1, _now);

        Should.Throw<ArgumentException>(() => first.CreateRestoredFrom(first, _later));
    }

    [Fact]
    public void A_version_of_another_project_or_owner_cannot_be_restored()
    {
        PlanVersion current = PlanVersion.CreateFirst(_owner, _project, _run, 2, _now);
        PlanVersion otherProject = PlanVersion.CreateFirst(_owner, ProjectId.New(), _run, 1, _now);
        PlanVersion otherOwner = PlanVersion.CreateFirst(new UserId(Guid.NewGuid()), _project, _run, 1, _now);

        Should.Throw<ArgumentException>(() => current.CreateRestoredFrom(otherProject, _later));
        Should.Throw<ArgumentException>(() => current.CreateRestoredFrom(otherOwner, _later));
        Should.Throw<ArgumentNullException>(() => current.CreateRestoredFrom(null!, _later));
    }
}
