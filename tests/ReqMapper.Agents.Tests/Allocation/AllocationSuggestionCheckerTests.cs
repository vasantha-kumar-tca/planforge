using ReqMapper.Agents.Abstractions.Allocation;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Agents.Allocation;
using static ReqMapper.Agents.Tests.TestData.AllocationBuilder;

namespace ReqMapper.Agents.Tests.Allocation;

public sealed class AllocationSuggestionCheckerTests
{
    private readonly PlanAllocator _allocator = new();

    private SuggestionCheck Check(AllocationRequest input, params TaskPin[] suggested) =>
        new AllocationSuggestionChecker(_allocator).Check(input, _allocator.Allocate(input), suggested);

    private static TaskPin Pin(string taskId, int member) => new(taskId, Id(member));

    /// <summary>Two members who both hold X with 40 hours; the allocator gives T1 and T3 to the first and T2 to the second.</summary>
    private static AllocationRequest TwoGeneralists(params TaskPin[] pins) =>
        new(
            [Task("T1", "X", 30m), Task("T2", "X", 30m), Task("T3", "X", 10m)],
            Pool(Person(1, 40m, "X"), Person(2, 40m, "X")),
            Policy,
            Weeks,
            pins);

    [Fact]
    public void A_pin_on_a_task_that_is_not_in_the_plan_is_rejected_as_an_unknown_task()
    {
        SuggestionCheck result = Check(TwoGeneralists(), Pin("T9", 1));

        result.Accepted.ShouldBeFalse();
        result.Reason.ShouldBe(RejectionReason.UnknownTask);
        result.AffectedTaskId.ShouldBe("T9");
    }

    [Fact]
    public void A_pin_on_a_member_outside_the_pool_is_rejected_as_an_unknown_member()
    {
        SuggestionCheck result = Check(TwoGeneralists(), Pin("T1", 7));

        result.Reason.ShouldBe(RejectionReason.UnknownMember);
        result.AffectedTaskId.ShouldBe("T1");
    }

    [Fact]
    public void A_pin_on_a_member_without_the_skill_is_rejected_as_not_qualified()
    {
        AllocationRequest input = Request(Pool(Person(1, 40m, "X"), Person(2, 40m, "Y")), Task("T1", "X", 8m));

        SuggestionCheck result = Check(input, Pin("T1", 2));

        result.Reason.ShouldBe(RejectionReason.MemberNotQualified);
        result.AffectedTaskId.ShouldBe("T1");
    }

    [Fact]
    public void A_pin_that_would_override_a_pin_of_the_user_is_rejected()
    {
        SuggestionCheck result = Check(TwoGeneralists(Pin("T1", 1)), Pin("T1", 2));

        result.Reason.ShouldBe(RejectionReason.ConflictsWithUserPin);
        result.AffectedTaskId.ShouldBe("T1");
    }

    [Fact]
    public void A_pin_equal_to_the_pin_of_the_user_changes_nothing()
    {
        SuggestionCheck result = Check(TwoGeneralists(Pin("T1", 1)), Pin("T1", 1));

        result.Reason.ShouldBe(RejectionReason.NoChange);
        result.AffectedTaskId.ShouldBeNull();
    }

    [Fact]
    public void A_pin_to_a_member_who_already_holds_the_task_changes_nothing()
    {
        SuggestionCheck result = Check(TwoGeneralists(), Pin("T2", 2));

        result.Reason.ShouldBe(RejectionReason.NoChange);
    }

    [Fact]
    public void A_pin_to_a_qualified_member_without_enough_hours_is_rejected_for_exceeding_available_hours()
    {
        AllocationRequest input = Request(Pool(Person(1, 40m, "X"), Person(2, 10m, "X")), Task("T1", "X", 20m));

        SuggestionCheck result = Check(input, Pin("T1", 2));

        result.Reason.ShouldBe(RejectionReason.ExceedsAvailableHours);
        result.AffectedTaskId.ShouldBe("T1");
    }

    [Fact]
    public void A_pin_that_leaves_another_assigned_task_without_hours_is_rejected_and_names_that_task()
    {
        AllocationRequest input = Request(
            Pool(Person(1, 40m, "X", "Y"), Person(2, 40m, "X")), Task("T1", "X", 30m), Task("T2", "Y", 30m));

        SuggestionCheck result = Check(input, Pin("T1", 1));

        result.Reason.ShouldBe(RejectionReason.WouldUnassignOtherTask);
        result.AffectedTaskId.ShouldBe("T2");
    }

    [Fact]
    public void A_pin_that_moves_work_is_accepted_with_the_hours_each_member_gains_and_loses()
    {
        SuggestionCheck result = Check(TwoGeneralists(), Pin("T3", 2));

        result.Accepted.ShouldBeTrue();
        result.Reason.ShouldBeNull();
        result.HoursChanges.ShouldBe([new MemberHoursChange(Id(1), 40m, 30m), new MemberHoursChange(Id(2), 30m, 40m)]);
        result.NewlyAssignedTaskIds.ShouldBeEmpty();
        result.MovedTasks.ShouldBeEmpty();
    }

    [Fact]
    public void A_task_that_changes_hands_without_being_pinned_is_reported_as_moved_with_its_new_member()
    {
        SuggestionCheck result = Check(TwoGeneralists(), Pin("T1", 2));

        result.Accepted.ShouldBeTrue();
        result.MovedTasks.ShouldBe([new MovedTask("T2", Id(1))]);
        result.HoursChanges.ShouldBeEmpty();
    }

    [Fact]
    public void A_task_that_was_unassigned_and_gets_an_assignee_is_reported_as_newly_assigned()
    {
        AllocationRequest input = TwoGeneralists();
        AllocationResult storedWithGap = new(
            [new Assignment("T1", Id(1), 30m), new Assignment("T2", Id(2), 30m)],
            [new UnassignedTask("T3", UnassignedReason.InsufficientCapacity)],
            [new MemberLoad(Id(1), 40m, 30m), new MemberLoad(Id(2), 40m, 30m)],
            []);

        SuggestionCheck result = new AllocationSuggestionChecker(_allocator).Check(input, storedWithGap, [Pin("T3", 2)]);

        result.Accepted.ShouldBeTrue();
        result.NewlyAssignedTaskIds.ShouldBe(["T3"]);
        result.HoursChanges.ShouldBe([new MemberHoursChange(Id(2), 30m, 40m)]);
        result.MovedTasks.ShouldBeEmpty();
    }

    [Fact]
    public void Suggested_pins_are_added_to_the_pins_the_user_already_set_and_the_user_pin_stays()
    {
        SuggestionCheck result = Check(TwoGeneralists(Pin("T3", 2)), Pin("T1", 2));

        result.Accepted.ShouldBeTrue();
        result.MovedTasks.ShouldBe([new MovedTask("T2", Id(1))]);
        result.HoursChanges.ShouldBeEmpty();
    }

    [Fact]
    public void A_refused_suggestion_carries_no_diff()
    {
        SuggestionCheck result = Check(TwoGeneralists(), Pin("T9", 1));

        result.HoursChanges.ShouldBeEmpty();
        result.NewlyAssignedTaskIds.ShouldBeEmpty();
        result.MovedTasks.ShouldBeEmpty();
    }
}
