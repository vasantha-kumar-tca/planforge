using PlanForge.Domain.Ownership;
using PlanForge.Domain.Planning;
using PlanForge.Domain.Projects;

namespace PlanForge.Domain.Tests.Planning;

public sealed class WhatIfChangeTests
{
    private static readonly DateTimeOffset _now = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid _member = Guid.Parse("5b0f8f5e-2c4a-4f53-9d3e-6a1d2b7c9e11");

    [Fact]
    public void Leave_keeps_the_person_the_weeks_and_the_hours()
    {
        WhatIfChange change = WhatIfChange.Leave(_member, 80m, 2m);

        change.Kind.ShouldBe(WhatIfChangeKind.Leave);
        change.MemberId.ShouldBe(_member);
        change.LeaveWeeks.ShouldBe(2m);
        change.LeaveHours.ShouldBe(80m);
    }

    [Fact]
    public void Leave_may_be_given_in_hours_only()
    {
        WhatIfChange.Leave(_member, 16m, null).LeaveWeeks.ShouldBeNull();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Leave_needs_hours_above_zero(double hours)
    {
        Should.Throw<ArgumentOutOfRangeException>(() => WhatIfChange.Leave(_member, (decimal)hours, null));
    }

    [Fact]
    public void Leave_weeks_when_given_must_be_above_zero()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => WhatIfChange.Leave(_member, 8m, 0m));
    }

    [Fact]
    public void Weekly_capacity_keeps_both_values_and_allows_zero()
    {
        WhatIfChange change = WhatIfChange.WeeklyCapacity(_member, 40m, 0m);

        change.Kind.ShouldBe(WhatIfChangeKind.WeeklyCapacity);
        change.FromWeeklyHours.ShouldBe(40m);
        change.ToWeeklyHours.ShouldBe(0m);
    }

    [Fact]
    public void Weekly_capacity_rejects_negative_hours()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => WhatIfChange.WeeklyCapacity(_member, -1m, 20m));
        Should.Throw<ArgumentOutOfRangeException>(() => WhatIfChange.WeeklyCapacity(_member, 40m, -1m));
    }

    [Fact]
    public void Add_member_keeps_the_weekly_hours()
    {
        WhatIfChange change = WhatIfChange.AddMember(_member, 32m);

        change.Kind.ShouldBe(WhatIfChangeKind.AddMember);
        change.ToWeeklyHours.ShouldBe(32m);
        Should.Throw<ArgumentOutOfRangeException>(() => WhatIfChange.AddMember(_member, -1m));
    }

    [Fact]
    public void Add_placeholder_keeps_the_label_and_the_weekly_hours()
    {
        WhatIfChange change = WhatIfChange.AddPlaceholder(_member, "Senior Angular developer", 40m);

        change.Kind.ShouldBe(WhatIfChangeKind.AddPlaceholder);
        change.PlaceholderLabel.ShouldBe("Senior Angular developer");
        change.ToWeeklyHours.ShouldBe(40m);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Add_placeholder_needs_a_label(string label)
    {
        Should.Throw<ArgumentException>(() => WhatIfChange.AddPlaceholder(_member, label, 40m));
    }

    [Fact]
    public void Remove_member_names_only_the_person()
    {
        WhatIfChange change = WhatIfChange.RemoveMember(_member);

        change.Kind.ShouldBe(WhatIfChangeKind.RemoveMember);
        change.MemberId.ShouldBe(_member);
        change.TaskId.ShouldBeNull();
    }

    [Fact]
    public void Pin_and_unpin_keep_the_task_and_the_person()
    {
        WhatIfChange pin = WhatIfChange.Pin("T14", _member);
        WhatIfChange unpin = WhatIfChange.Unpin("T14", _member);

        pin.Kind.ShouldBe(WhatIfChangeKind.Pin);
        pin.TaskId.ShouldBe("T14");
        unpin.Kind.ShouldBe(WhatIfChangeKind.Unpin);
        unpin.MemberId.ShouldBe(_member);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Pin_and_unpin_need_a_task(string taskId)
    {
        Should.Throw<ArgumentException>(() => WhatIfChange.Pin(taskId, _member));
        Should.Throw<ArgumentException>(() => WhatIfChange.Unpin(taskId, _member));
    }

    [Fact]
    public void Every_change_needs_a_person()
    {
        Should.Throw<ArgumentException>(() => WhatIfChange.RemoveMember(Guid.Empty));
    }

    [Fact]
    public void An_unknown_kind_is_a_programmer_error()
    {
        Should.Throw<ArgumentOutOfRangeException>(
            () => new WhatIfChange((WhatIfChangeKind)99, _member, null, null, null, null, null, null));
    }

    [Fact]
    public void A_version_made_by_what_if_counts_up_and_records_the_changes()
    {
        PlanVersion first = PlanVersion.CreateFirst(new UserId(Guid.NewGuid()), ProjectId.New(), PlanningRunId.New(), 1, _now);
        WhatIfChange[] changes = [WhatIfChange.Leave(_member, 80m, 2m), WhatIfChange.RemoveMember(Guid.NewGuid())];

        PlanVersion second = first.CreateNextWithWhatIf(changes, _now.AddMinutes(1));

        second.Number.ShouldBe(2);
        second.BasedOnVersionId.ShouldBe(first.Id);
        second.WhatIfChanges.ShouldBe(changes);
        second.Origin.ShouldBe(PlanVersionOrigin.WhatIf);
        second.PinChanges.ShouldBeNull();
        second.EstimateChange.ShouldBeNull();
        first.WhatIfChanges.ShouldBeEmpty();
        first.Origin.ShouldBe(PlanVersionOrigin.PlanningRun);
    }

    [Fact]
    public void A_version_made_by_what_if_needs_at_least_one_change()
    {
        PlanVersion first = PlanVersion.CreateFirst(new UserId(Guid.NewGuid()), ProjectId.New(), PlanningRunId.New(), 1, _now);

        Should.Throw<ArgumentException>(() => first.CreateNextWithWhatIf([], _now));
        Should.Throw<ArgumentNullException>(() => first.CreateNextWithWhatIf(null!, _now));
    }

    [Fact]
    public void The_origin_rule_puts_restore_before_what_if_and_what_if_before_the_other_kinds()
    {
        var restored = new RestoredFrom(PlanVersionId.New(), 1);

        PlanVersionOriginRule.Of(restored, null, false, false, true).ShouldBe(PlanVersionOrigin.Restore);
        PlanVersionOriginRule.Of(null, "SG1", true, true, true).ShouldBe(PlanVersionOrigin.WhatIf);
        PlanVersionOriginRule.Of(null, "SG1", true, true, false).ShouldBe(PlanVersionOrigin.AppliedSuggestion);
        PlanVersionOriginRule.Of(null, null, false, false, false).ShouldBe(PlanVersionOrigin.PlanningRun);
    }
}
