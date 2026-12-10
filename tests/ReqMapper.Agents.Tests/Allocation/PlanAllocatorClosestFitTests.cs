using ReqMapper.Agents.Abstractions.Allocation;
using ReqMapper.Agents.Abstractions.Matching;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Agents.Allocation;
using static ReqMapper.Agents.Tests.TestData.AllocationBuilder;
using static ReqMapper.Agents.Tests.TestData.PoolBuilder;

namespace ReqMapper.Agents.Tests.Allocation;

public sealed class PlanAllocatorClosestFitTests
{
    private readonly PlanAllocator _allocator = new();

    private AllocationResult Allocate(PoolAvailability pool, params PlanTask[] tasks) => _allocator.Allocate(Request(pool, tasks));

    [Fact]
    public void A_task_goes_to_the_member_whose_level_is_closest_to_the_minimum()
    {
        PoolAvailability pool = Pool(Person(1, 200m, 0m, (".NET", 5)), Person(2, 100m, 0m, (".NET", 3)));

        AllocationResult result = Allocate(pool, Task("T1", ".NET", 20m, minimumProficiency: 3));

        result.Assignments.ShouldBe([new Assignment("T1", Id(2), 20m)]);
    }

    [Fact]
    public void A_task_is_not_split_to_keep_the_closest_fit_when_a_senior_member_can_take_it_whole()
    {
        PoolAvailability pool = Pool(Person(1, 200m, 0m, (".NET", 5)), Person(2, 10m, 0m, (".NET", 3)));

        AllocationResult result = Allocate(pool, Task("T1", ".NET", 20m, minimumProficiency: 3));

        result.Assignments.ShouldBe([new Assignment("T1", Id(1), 20m)]);
    }

    [Fact]
    public void A_split_task_gives_portions_to_the_closest_fit_members_first()
    {
        PoolAvailability pool = Pool(
            Person(1, 30m, 0m, (".NET", 5)), Person(2, 12m, 0m, (".NET", 3)), Person(3, 20m, 0m, (".NET", 4)));

        AllocationResult result = Allocate(pool, Task("T1", ".NET", 40m, minimumProficiency: 3));

        result.Assignments.ShouldBe([new Assignment("T1", Id(1), 8m), new Assignment("T1", Id(2), 12m), new Assignment("T1", Id(3), 20m)]);
        result.Assignments.ShouldAllBe(portion => portion.Hours >= Policy.MinimumSplitHours);
    }

    [Fact]
    public void Members_at_the_same_level_are_ordered_by_free_hours_then_member_id_whatever_the_input_order()
    {
        MemberAvailability[] members =
        [
            Person(1, 20m, 0m, (".NET", 4)),
            Person(2, 50m, 0m, (".NET", 4)),
            Person(3, 50m, 0m, (".NET", 4)),
        ];
        PlanTask[] tasks = [Task("T1", ".NET", 10m, minimumProficiency: 3), Task("T2", ".NET", 10m, minimumProficiency: 3)];

        AllocationResult forward = Allocate(Pool(members), tasks);
        AllocationResult reversed = Allocate(Pool([.. members.Reverse()]), [.. tasks.Reverse()]);

        forward.Assignments.ShouldBe([new Assignment("T1", Id(2), 10m), new Assignment("T2", Id(3), 10m)]);
        reversed.Assignments.ShouldBe(forward.Assignments);
    }

    [Fact]
    public void A_confirmed_alias_counts_as_an_exact_fit()
    {
        ConfirmedAliasGroup[] groups = [new ConfirmedAliasGroup(Key(".NET"), [Key("C#")])];
        PoolAvailability pool = Pool(groups, Person(1, 100m, 0m, (".NET", 5)), Person(2, 100m, 0m, ("C#", 3)));

        AllocationResult result = Allocate(pool, Task("T1", ".NET", 20m, minimumProficiency: 3));

        result.Assignments.ShouldBe([new Assignment("T1", Id(2), 20m)]);
    }

    [Fact]
    public void The_level_held_in_a_confirmed_alias_group_is_its_highest_member_level()
    {
        ConfirmedAliasGroup[] groups = [new ConfirmedAliasGroup(Key(".NET"), [Key("C#")])];
        PoolAvailability pool = Pool(groups, Person(1, 100m, 0m, (".NET", 2), ("C#", 5)), Person(2, 100m, 0m, (".NET", 4)));

        AllocationResult result = Allocate(pool, Task("T1", ".NET", 20m, minimumProficiency: 3));

        result.Assignments.ShouldBe([new Assignment("T1", Id(2), 20m)]);
    }

    [Fact]
    public void A_pin_wins_whatever_the_level()
    {
        PoolAvailability pool = Pool(Person(1, 100m, 0m, (".NET", 5)), Person(2, 100m, 0m, (".NET", 3)));

        AllocationResult result = _allocator.Allocate(
            new AllocationRequest([Task("T1", ".NET", 20m, minimumProficiency: 3)], pool, Policy, Weeks, [new TaskPin("T1", Id(1))]));

        result.Assignments.ShouldBe([new Assignment("T1", Id(1), 20m)]);
    }

    [Fact]
    public void A_task_nobody_meets_the_minimum_for_is_unassigned_with_no_qualified_member()
    {
        PoolAvailability pool = Pool(Person(1, 100m, 0m, (".NET", 2)), Person(2, 100m, 0m, (".NET", 1)));

        AllocationResult result = Allocate(pool, Task("T1", ".NET", 20m, minimumProficiency: 3));

        result.Assignments.ShouldBeEmpty();
        result.Unassigned.ShouldBe([new UnassignedTask("T1", UnassignedReason.NoQualifiedMember)]);
    }

    [Fact]
    public void The_closest_level_beats_a_specialist()
    {
        PoolAvailability pool = Pool(
            Person(1, 100m, 0m, (".NET", 5)),
            Person(2, 100m, 0m, (".NET", 3), ("Angular", 3), ("SQL", 3)));

        AllocationResult result = Allocate(
            pool, Task("T1", ".NET", 20m, minimumProficiency: 3), Task("T2", "Angular", 10m), Task("T3", "SQL", 10m));

        result.Assignments.Single(assignment => assignment.TaskId == "T1").MemberId.ShouldBe(Id(2));
    }
}
