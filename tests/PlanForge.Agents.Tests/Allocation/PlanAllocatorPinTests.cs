using PlanForge.Agents.Abstractions.Allocation;
using PlanForge.Agents.Abstractions.Matching;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Allocation;
using static PlanForge.Agents.Tests.TestData.AllocationBuilder;

namespace PlanForge.Agents.Tests.Allocation;

public sealed class PlanAllocatorPinTests
{
    private readonly PlanAllocator _allocator = new();

    private AllocationResult Allocate(PoolAvailability pool, IReadOnlyList<TaskPin> pins, params PlanTask[] tasks) =>
        _allocator.Allocate(new AllocationRequest(tasks, pool, Policy, Weeks, pins));

    private static TaskPin Pin(string taskId, int member) => new(taskId, Id(member));

    [Fact]
    public void A_pinned_task_goes_whole_to_the_pinned_member_instead_of_the_default_choice()
    {
        PoolAvailability pool = Pool(Person(1, 40m, "Angular"), Person(2, 40m, "Angular"));

        AllocationResult result = Allocate(pool, [Pin("T1", 2)], Task("T1", "Angular", 16m));

        result.Assignments.ShouldBe([new Assignment("T1", Id(2), 16m)]);
        result.Unassigned.ShouldBeEmpty();
    }

    [Fact]
    public void Without_the_pin_the_same_task_goes_to_the_lowest_member_id()
    {
        PoolAvailability pool = Pool(Person(1, 40m, "Angular"), Person(2, 40m, "Angular"));

        AllocationResult result = Allocate(pool, [], Task("T1", "Angular", 16m));

        result.Assignments.ShouldBe([new Assignment("T1", Id(1), 16m)]);
    }

    [Fact]
    public void Pinned_tasks_take_their_hours_before_unpinned_tasks()
    {
        PoolAvailability pool = Pool(Person(1, 40m, "Angular"));

        AllocationResult result = Allocate(pool, [Pin("T2", 1)], Task("T1", "Angular", 30m), Task("T2", "Angular", 30m));

        result.Assignments.ShouldBe([new Assignment("T2", Id(1), 30m)]);
        result.Unassigned.ShouldBe([new UnassignedTask("T1", UnassignedReason.InsufficientCapacity)]);
    }

    [Fact]
    public void A_pinned_task_is_never_split_across_members()
    {
        PoolAvailability pool = Pool(Person(1, 40m, "Angular"), Person(2, 40m, "Angular"));

        AllocationResult result = Allocate(pool, [Pin("T1", 1)], Task("T1", "Angular", 60m));

        result.Assignments.ShouldBeEmpty();
        result.Unassigned.ShouldBe([new UnassignedTask("T1", UnassignedReason.PinnedMemberOverCapacity)]);
    }

    [Fact]
    public void A_pinned_task_that_exactly_fills_the_member_is_assigned()
    {
        AllocationResult result = Allocate(Pool(Person(1, 40m, "Angular")), [Pin("T1", 1)], Task("T1", "Angular", 40m));

        result.Assignments.ShouldBe([new Assignment("T1", Id(1), 40m)]);
    }

    [Fact]
    public void A_pinned_task_one_hour_over_the_member_is_unassigned_for_pin_over_capacity()
    {
        AllocationResult result = Allocate(Pool(Person(1, 40m, "Angular")), [Pin("T1", 1)], Task("T1", "Angular", 41m));

        result.Unassigned.ShouldBe([new UnassignedTask("T1", UnassignedReason.PinnedMemberOverCapacity)]);
    }

    [Fact]
    public void A_pin_to_a_member_without_the_skill_leaves_the_task_unassigned_even_when_others_qualify()
    {
        PoolAvailability pool = Pool(Person(1, 40m, "Angular"), Person(2, 40m, "Python"));

        AllocationResult result = Allocate(pool, [Pin("T1", 2)], Task("T1", "Angular", 8m));

        result.Assignments.ShouldBeEmpty();
        result.Unassigned.ShouldBe([new UnassignedTask("T1", UnassignedReason.PinnedMemberNotQualified)]);
    }

    [Fact]
    public void A_pin_to_a_member_below_the_needed_proficiency_is_not_qualified()
    {
        PoolAvailability pool = Pool(Person(1, 40m, "Angular"), Person(2, 40m, 0m, ("Angular", 1)));

        AllocationResult result = Allocate(pool, [Pin("T1", 2)], Task("T1", "Angular", 8m, minimumProficiency: 3));

        result.Unassigned.ShouldBe([new UnassignedTask("T1", UnassignedReason.PinnedMemberNotQualified)]);
    }

    [Fact]
    public void When_no_pool_member_qualifies_the_skill_gap_wins_over_the_pin_reasons()
    {
        PoolAvailability pool = Pool(Person(1, 40m, "Angular"), Person(2, 40m, "Python"));

        AllocationResult result = Allocate(pool, [Pin("T1", 2)], Task("T1", "Cobol", 8m));

        result.Unassigned.ShouldBe([new UnassignedTask("T1", UnassignedReason.NoQualifiedMember)]);
    }

    [Fact]
    public void Not_qualified_is_reported_before_over_capacity()
    {
        PoolAvailability pool = Pool(Person(1, 40m, "Angular"), Person(2, 4m, "Python"));

        AllocationResult result = Allocate(pool, [Pin("T1", 2)], Task("T1", "Angular", 20m));

        result.Unassigned.ShouldBe([new UnassignedTask("T1", UnassignedReason.PinnedMemberNotQualified)]);
    }

    [Fact]
    public void A_failed_pin_does_not_disturb_the_other_pins()
    {
        PoolAvailability pool = Pool(Person(1, 40m, "Angular"), Person(2, 40m, "Angular"));

        AllocationResult result = Allocate(
            pool, [Pin("T1", 2), Pin("T2", 1)], Task("T1", "Angular", 50m), Task("T2", "Angular", 10m));

        result.Assignments.ShouldBe([new Assignment("T2", Id(1), 10m)]);
        result.Unassigned.ShouldBe([new UnassignedTask("T1", UnassignedReason.PinnedMemberOverCapacity)]);
    }

    [Fact]
    public void A_failed_pin_consumes_no_hours()
    {
        AllocationResult result = Allocate(Pool(Person(1, 40m, "Angular")), [Pin("T1", 1)], Task("T1", "Angular", 50m));

        result.Loads.Single().AssignedHours.ShouldBe(0m);
    }

    [Fact]
    public void Pinned_tasks_are_allocated_in_task_id_order_when_hours_compete()
    {
        PoolAvailability pool = Pool(Person(1, 40m, "Angular"));

        AllocationResult result = Allocate(pool, [Pin("T2", 1), Pin("T1", 1)], Task("T1", "Angular", 30m), Task("T2", "Angular", 30m));

        result.Assignments.ShouldBe([new Assignment("T1", Id(1), 30m)]);
        result.Unassigned.ShouldBe([new UnassignedTask("T2", UnassignedReason.PinnedMemberOverCapacity)]);
    }

    [Fact]
    public void The_order_of_the_pins_and_the_tasks_does_not_change_the_result()
    {
        PoolAvailability pool = Pool(Person(1, 40m, "Angular"), Person(2, 40m, "Angular", "Python"));
        PlanTask[] tasks = [Task("T1", "Angular", 20m), Task("T2", "Python", 20m), Task("T3", "Angular", 30m)];
        TaskPin[] pins = [Pin("T3", 2), Pin("T1", 1)];

        AllocationResult forward = Allocate(pool, pins, tasks);
        AllocationResult reversed = Allocate(pool, [.. pins.Reverse()], [.. tasks.Reverse()]);

        reversed.Assignments.ShouldBe(forward.Assignments);
        reversed.Unassigned.ShouldBe(forward.Unassigned);
        reversed.Loads.ShouldBe(forward.Loads);
        reversed.StoryOwners.ShouldBe(forward.StoryOwners);
    }

    [Fact]
    public void Story_owners_follow_the_pinned_assignments()
    {
        PoolAvailability pool = Pool(Person(1, 40m, "Angular"), Person(2, 40m, "Angular"));

        AllocationResult result = Allocate(pool, [Pin("T1", 2)], Task("T1", "Angular", 16m, storyId: "S1.1"));

        result.StoryOwners.ShouldBe([new StoryOwner("S1.1", Id(2), 16m)]);
    }

    [Fact]
    public void A_task_left_unassigned_by_its_pin_gives_its_story_no_owner()
    {
        PoolAvailability pool = Pool(Person(1, 40m, "Angular"), Person(2, 40m, "Python"));

        AllocationResult result = Allocate(pool, [Pin("T1", 2)], Task("T1", "Angular", 8m, storyId: "S1.1"));

        result.StoryOwners.ShouldBeEmpty();
    }

    [Fact]
    public void A_pin_on_an_unknown_task_is_rejected()
    {
        ArgumentException error = Should.Throw<ArgumentException>(
            () => Allocate(Pool(Person(1, 40m, "Angular")), [Pin("T9", 1)], Task("T1", "Angular", 8m)));

        error.Message.ShouldContain("T9");
    }

    [Fact]
    public void A_pin_on_a_member_outside_the_pool_is_rejected()
    {
        Should.Throw<ArgumentException>(
            () => Allocate(Pool(Person(1, 40m, "Angular")), [Pin("T1", 7)], Task("T1", "Angular", 8m)));
    }

    [Fact]
    public void Two_pins_on_one_task_are_rejected()
    {
        PoolAvailability pool = Pool(Person(1, 40m, "Angular"), Person(2, 40m, "Angular"));

        ArgumentException error = Should.Throw<ArgumentException>(
            () => Allocate(pool, [Pin("T1", 1), Pin("T1", 2)], Task("T1", "Angular", 8m)));

        error.Message.ShouldContain("T1");
    }
}
