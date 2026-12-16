using PlanForge.Agents.Abstractions.Allocation;
using PlanForge.Agents.Abstractions.Matching;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Allocation;
using PlanForge.Agents.Tests.TestData;
using static PlanForge.Agents.Tests.TestData.AllocationBuilder;

namespace PlanForge.Agents.Tests.Allocation;

public sealed class PlanAllocatorTests
{
    private readonly PlanAllocator _allocator = new();

    private AllocationResult Allocate(PoolAvailability pool, params PlanTask[] tasks) => _allocator.Allocate(Request(pool, tasks));

    private static decimal HoursOf(AllocationResult result, string taskId) =>
        result.Assignments.Where(a => a.TaskId == taskId).Sum(a => a.Hours);

    private static MemberLoad LoadOf(AllocationResult result, int member) => result.Loads.Single(load => load.MemberId == Id(member));

    [Fact]
    public void A_task_that_exactly_fills_the_capacity_of_a_member_is_assigned_to_them()
    {
        AllocationResult result = Allocate(Pool(Person(1, 40m, "Angular")), Task("T1", "Angular", 40m));

        result.Assignments.ShouldBe([new Assignment("T1", Id(1), 40m)]);
        result.Unassigned.ShouldBeEmpty();
        LoadOf(result, 1).ShouldBe(new MemberLoad(Id(1), 40m, 40m));
    }

    [Fact]
    public void A_task_one_hour_over_the_capacity_is_unassigned_for_insufficient_capacity()
    {
        AllocationResult result = Allocate(Pool(Person(1, 40m, "Angular")), Task("T1", "Angular", 41m));

        result.Assignments.ShouldBeEmpty();
        result.Unassigned.ShouldBe([new UnassignedTask("T1", UnassignedReason.InsufficientCapacity)]);
        LoadOf(result, 1).AssignedHours.ShouldBe(0m);
    }

    [Fact]
    public void The_capacity_ceiling_reduces_the_hours_a_member_can_take()
    {
        var policy = new AllocationPolicy(0.8m, 4m, 400m);
        var request = new AllocationRequest([Task("T1", "Angular", 33m)], Pool(Person(1, 40m, "Angular")), policy, 1, []);

        AllocationResult result = _allocator.Allocate(request);

        LoadOf(result, 1).AvailableHours.ShouldBe(32m);
        result.Unassigned.Select(u => u.TaskId).ShouldBe(["T1"]);
    }

    [Fact]
    public void A_member_with_leave_has_fewer_hours_to_assign()
    {
        MemberAvailability onLeave = Person(1, 40m, 16m, ("Angular", 3));

        AllocationResult result = Allocate(Pool(onLeave), Task("T1", "Angular", 25m));

        LoadOf(result, 1).AvailableHours.ShouldBe(24m);
        result.Unassigned.ShouldNotBeEmpty();
    }

    [Fact]
    public void A_member_whose_leave_covers_all_hours_has_zero_available_and_takes_nothing()
    {
        MemberAvailability away = Person(1, 40m, 400m, ("Angular", 3));

        AllocationResult result = Allocate(Pool(away), Task("T1", "Angular", 4m));

        LoadOf(result, 1).AvailableHours.ShouldBe(0m);
        result.Unassigned.ShouldBe([new UnassignedTask("T1", UnassignedReason.InsufficientCapacity)]);
    }

    [Fact]
    public void A_task_nobody_holds_the_skill_for_is_unassigned_with_no_qualified_member()
    {
        AllocationResult result = Allocate(Pool(Person(1, 40m, "Angular")), Task("T1", "Cobol", 8m));

        result.Unassigned.ShouldBe([new UnassignedTask("T1", UnassignedReason.NoQualifiedMember)]);
    }

    [Fact]
    public void A_member_below_the_minimum_proficiency_does_not_qualify()
    {
        MemberAvailability junior = Person(1, 40m, 0m, ("Angular", 2));

        AllocationResult result = Allocate(Pool(junior), Task("T1", "Angular", 8m, minimumProficiency: 3));

        result.Unassigned.ShouldBe([new UnassignedTask("T1", UnassignedReason.NoQualifiedMember)]);
    }

    [Fact]
    public void A_member_exactly_at_the_minimum_proficiency_qualifies()
    {
        MemberAvailability exact = Person(1, 40m, 0m, ("Angular", 3));

        AllocationResult result = Allocate(Pool(exact), Task("T1", "Angular", 8m, minimumProficiency: 3));

        result.Assignments.Select(a => a.MemberId).ShouldBe([Id(1)]);
    }

    [Fact]
    public void A_holder_of_an_alias_qualifies_for_the_canonical_skill()
    {
        PoolAvailability pool = Pool([PoolBuilder.Group(".NET", "C#")], Person(1, 40m, "C#"));

        AllocationResult result = Allocate(pool, Task("T1", ".NET", 8m));

        result.Assignments.Select(a => a.MemberId).ShouldBe([Id(1)]);
    }

    [Fact]
    public void A_task_is_split_across_members_when_no_one_can_take_it_whole()
    {
        AllocationResult result = Allocate(Pool(Person(1, 30m, "Angular"), Person(2, 20m, "Angular")), Task("T1", "Angular", 40m));

        result.Assignments.ShouldBe([new Assignment("T1", Id(1), 30m), new Assignment("T1", Id(2), 10m)]);
    }

    [Fact]
    public void A_task_of_exactly_twice_the_minimum_portion_can_be_split()
    {
        AllocationResult result = Allocate(Pool(Person(1, 4m, "Angular"), Person(2, 4m, "Angular")), Task("T1", "Angular", 8m));

        result.Assignments.ShouldBe([new Assignment("T1", Id(1), 4m), new Assignment("T1", Id(2), 4m)]);
    }

    [Fact]
    public void A_task_under_twice_the_minimum_portion_is_never_split()
    {
        AllocationResult result = Allocate(Pool(Person(1, 4m, "Angular"), Person(2, 4m, "Angular")), Task("T1", "Angular", 7.5m));

        result.Assignments.ShouldBeEmpty();
        result.Unassigned.ShouldBe([new UnassignedTask("T1", UnassignedReason.InsufficientCapacity)]);
    }

    [Fact]
    public void A_split_leaves_the_last_portion_at_the_minimum_instead_of_a_sliver()
    {
        AllocationResult result = Allocate(Pool(Person(1, 8m, "Angular"), Person(2, 4m, "Angular")), Task("T1", "Angular", 10m));

        result.Assignments.ShouldBe([new Assignment("T1", Id(1), 6m), new Assignment("T1", Id(2), 4m)]);
    }

    [Fact]
    public void A_candidate_whose_hours_would_leave_a_sliver_and_cannot_give_the_minimum_is_skipped()
    {
        // Member 1 has 5 h free, member 2 has 4.5 h free. Taking 5 from member 1 leaves 5; member 2 would leave 0.5
        // (a sliver) and cannot give 1 h of the 4 h minimum, so it is skipped and the task stays unassigned.
        AllocationResult result = Allocate(Pool(Person(1, 5m, "Angular"), Person(2, 4.5m, "Angular")), Task("T1", "Angular", 10m));

        result.Assignments.ShouldBeEmpty();
        result.Unassigned.ShouldBe([new UnassignedTask("T1", UnassignedReason.InsufficientCapacity)]);
    }

    [Fact]
    public void A_task_the_pool_cannot_cover_completely_consumes_no_hours()
    {
        AllocationResult result = Allocate(Pool(Person(1, 10m, "Angular"), Person(2, 10m, "Angular")), Task("T1", "Angular", 30m));

        result.Assignments.ShouldBeEmpty();
        result.Loads.ShouldAllBe(load => load.AssignedHours == 0m);
    }

    [Fact]
    public void Hours_left_by_an_unassigned_task_remain_available_to_a_later_task()
    {
        AllocationResult result = Allocate(
            Pool(Person(1, 10m, "Angular")),
            Task("T1", "Angular", 30m),
            Task("T2", "Angular", 10m));

        result.Unassigned.Select(u => u.TaskId).ShouldBe(["T1"]);
        result.Assignments.ShouldBe([new Assignment("T2", Id(1), 10m)]);
    }

    [Fact]
    public void A_specialist_is_chosen_before_a_multi_skilled_member_so_the_multi_skilled_stay_free()
    {
        PoolAvailability pool = Pool(Person(1, 40m, "Angular", "TypeScript"), Person(2, 40m, "Angular"));

        AllocationResult result = Allocate(pool, Task("T1", "Angular", 8m), Task("T2", "TypeScript", 8m));

        result.Assignments.ShouldBe([new Assignment("T1", Id(2), 8m), new Assignment("T2", Id(1), 8m)]);
    }

    [Fact]
    public void Among_equally_specialised_members_the_one_with_most_free_hours_is_chosen()
    {
        AllocationResult result = Allocate(Pool(Person(1, 20m, "Angular"), Person(2, 30m, "Angular")), Task("T1", "Angular", 8m));

        result.Assignments.ShouldBe([new Assignment("T1", Id(2), 8m)]);
    }

    [Fact]
    public void A_complete_tie_is_broken_by_the_member_id()
    {
        AllocationResult result = Allocate(Pool(Person(2, 20m, "Angular"), Person(1, 20m, "Angular")), Task("T1", "Angular", 8m));

        result.Assignments.ShouldBe([new Assignment("T1", Id(1), 8m)]);
    }

    [Fact]
    public void The_only_holder_of_a_scarce_skill_keeps_their_hours_for_it()
    {
        // Member 1 is the only Rust holder and also knows Angular. Both tasks fit only if Angular goes to member 2.
        PoolAvailability pool = Pool(Person(1, 10m, "Rust", "Angular"), Person(2, 10m, "Angular"));

        AllocationResult result = Allocate(pool, Task("A", "Angular", 10m), Task("B", "Rust", 10m));

        result.Unassigned.ShouldBeEmpty();
        result.Assignments.ShouldBe([new Assignment("A", Id(2), 10m), new Assignment("B", Id(1), 10m)]);
    }

    [Fact]
    public void Among_tasks_with_equally_few_holders_the_largest_goes_first()
    {
        AllocationResult result = Allocate(
            Pool(Person(1, 10m, "Angular")),
            Task("T1", "Angular", 6m),
            Task("T2", "Angular", 10m));

        result.Assignments.ShouldBe([new Assignment("T2", Id(1), 10m)]);
        result.Unassigned.ShouldBe([new UnassignedTask("T1", UnassignedReason.InsufficientCapacity)]);
    }

    [Fact]
    public void The_result_is_the_same_whatever_the_order_of_tasks_and_members()
    {
        MemberAvailability[] members = [Person(1, 20m, "Angular", "Rust"), Person(2, 15m, "Angular"), Person(3, 25m, "Rust"), Person(4, 8m, "Angular", "Go")];
        PlanTask[] tasks = [Task("T1", "Angular", 18m), Task("T2", "Rust", 30m), Task("T3", "Go", 6m), Task("T4", "Angular", 12m), Task("T5", "Rust", 9m)];
        AllocationResult expected = Allocate(Pool(members), tasks);

        foreach (int seed in Enumerable.Range(0, 20))
        {
            var random = new Random(seed);
            AllocationResult shuffled = Allocate(Pool([.. members.OrderBy(_ => random.Next())]), [.. tasks.OrderBy(_ => random.Next())]);

            shuffled.Assignments.ShouldBe(expected.Assignments);
            shuffled.Unassigned.ShouldBe(expected.Unassigned);
            shuffled.Loads.ShouldBe(expected.Loads);
        }
    }

    [Fact]
    public void Every_member_of_the_pool_has_a_load_even_when_idle()
    {
        AllocationResult result = Allocate(Pool(Person(1, 40m, "Angular"), Person(2, 35m, "Rust")), Task("T1", "Angular", 8m));

        result.Loads.ShouldBe([new MemberLoad(Id(1), 40m, 8m), new MemberLoad(Id(2), 35m, 0m)]);
    }

    [Fact]
    public void No_tasks_gives_an_empty_allocation_with_loads()
    {
        AllocationResult result = Allocate(Pool(Person(1, 40m, "Angular")));

        result.Assignments.ShouldBeEmpty();
        result.Unassigned.ShouldBeEmpty();
        result.Loads.Count.ShouldBe(1);
    }

    [Fact]
    public void An_empty_pool_leaves_every_task_unassigned_for_no_qualified_member()
    {
        AllocationResult result = Allocate(Pool(), Task("T1", "Angular", 8m));

        result.Unassigned.ShouldBe([new UnassignedTask("T1", UnassignedReason.NoQualifiedMember)]);
        result.Loads.ShouldBeEmpty();
    }

    [Fact]
    public void Nobodys_assigned_hours_exceed_their_available_hours_for_any_generated_plan()
    {
        string[] skills = ["Angular", "Rust", "Go", "Sql", "Azure"];

        foreach (int seed in Enumerable.Range(0, 300))
        {
            var random = new Random(seed);
            MemberAvailability[] members =
            [
                .. Enumerable.Range(1, random.Next(1, 7)).Select(number => Person(
                    number,
                    random.Next(0, 41),
                    random.Next(0, 30),
                    [.. skills.Where(_ => random.Next(2) == 0).Select(skill => (skill, random.Next(1, 6)))])),
            ];
            PlanTask[] tasks =
            [
                .. Enumerable.Range(1, random.Next(0, 15)).Select(number => Task(
                    $"T{number}",
                    skills[random.Next(skills.Length)],
                    random.Next(1, 800) / 10m,
                    random.Next(1, 6))),
            ];
            var policy = new AllocationPolicy(random.Next(1, 11) / 10m, random.Next(1, 9), 400m);

            AllocationResult result = _allocator.Allocate(new AllocationRequest(tasks, Pool(members), policy, random.Next(1, 9), []));

            AssertInvariants(result, tasks, policy);
        }
    }

    private static void AssertInvariants(AllocationResult result, PlanTask[] tasks, AllocationPolicy policy)
    {
        foreach (MemberLoad load in result.Loads)
        {
            load.AssignedHours.ShouldBeLessThanOrEqualTo(load.AvailableHours);
            load.AssignedHours.ShouldBe(result.Assignments.Where(a => a.MemberId == load.MemberId).Sum(a => a.Hours));
        }

        foreach (PlanTask task in tasks)
        {
            bool unassigned = result.Unassigned.Any(u => u.TaskId == task.TaskId);
            decimal assigned = HoursOf(result, task.TaskId);

            (unassigned ? assigned == 0m : assigned == task.EstimatedHours).ShouldBeTrue($"{task.TaskId} must be wholly assigned or wholly unassigned");

            Assignment[] portions = [.. result.Assignments.Where(a => a.TaskId == task.TaskId)];
            if (portions.Length > 1)
            {
                portions.ShouldAllBe(portion => portion.Hours >= policy.MinimumSplitHours);
            }
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void An_estimate_that_is_not_above_zero_is_rejected(int hours)
    {
        Should.Throw<ArgumentException>(() => Allocate(Pool(Person(1, 40m, "Angular")), Task("T1", "Angular", hours)))
            .Message.ShouldContain("T1");
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void A_task_without_a_story_is_rejected(string storyId)
    {
        Should.Throw<ArgumentException>(() => Allocate(Pool(Person(1, 40m, "Angular")), Task("T1", "Angular", 8m, storyId: storyId)))
            .Message.ShouldContain("T1");
    }

    [Fact]
    public void A_task_id_used_twice_is_rejected()
    {
        Should.Throw<ArgumentException>(() => Allocate(Pool(Person(1, 40m, "Angular")), Task("T1", "Angular", 8m), Task("T1", "Angular", 8m)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void A_project_shorter_than_one_week_is_rejected(int weeks)
    {
        var request = new AllocationRequest([], Pool(), Policy, weeks, []);

        Should.Throw<ArgumentException>(() => _allocator.Allocate(request));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-0.5)]
    [InlineData(1.01)]
    public void A_capacity_ceiling_outside_zero_to_one_is_rejected(double ceiling)
    {
        var request = new AllocationRequest([], Pool(), Policy with { CapacityCeiling = (decimal)ceiling }, 1, []);

        Should.Throw<ArgumentException>(() => _allocator.Allocate(request));
    }

    [Fact]
    public void A_minimum_split_portion_of_zero_is_rejected()
    {
        var request = new AllocationRequest([], Pool(), Policy with { MinimumSplitHours = 0m }, 1, []);

        Should.Throw<ArgumentException>(() => _allocator.Allocate(request));
    }

    [Fact]
    public void A_member_with_negative_capacity_is_rejected()
    {
        Should.Throw<ArgumentException>(() => Allocate(Pool(Person(1, -1m, "Angular"))));
    }

    [Fact]
    public void A_member_with_negative_total_years_is_rejected()
    {
        MemberAvailability member = new(Id(1), [new SkillLevel(PoolBuilder.Key("Angular"), 3)], 40m, 0m, -1);

        Should.Throw<ArgumentException>(() => Allocate(Pool(member)));
    }

    [Fact]
    public void A_member_with_negative_skill_years_is_rejected()
    {
        MemberAvailability member = new(Id(1), [new SkillLevel(PoolBuilder.Key("Angular"), 3, -1)], 40m, 0m);

        Should.Throw<ArgumentException>(() => Allocate(Pool(member)));
    }

    [Fact]
    public void A_member_with_negative_leave_is_rejected()
    {
        Should.Throw<ArgumentException>(() => Allocate(Pool(Person(1, 40m, -1m, ("Angular", 3)))));
    }

    [Fact]
    public void A_member_listed_twice_is_rejected()
    {
        Should.Throw<ArgumentException>(() => Allocate(Pool(Person(1, 40m, "Angular"), Person(1, 40m, "Rust"))));
    }

    [Fact]
    public void Each_story_with_an_assigned_task_gets_the_member_with_most_hours_as_owner()
    {
        AllocationResult result = Allocate(
            Pool(Person(1, 40m, "Angular"), Person(2, 40m, "Rust")),
            Task("T1", "Angular", 30m, storyId: "S1.1"),
            Task("T2", "Rust", 8m, storyId: "S1.1"),
            Task("T3", "Rust", 20m, storyId: "S1.2"));

        result.StoryOwners.ShouldBe([new StoryOwner("S1.1", Id(1), 30m), new StoryOwner("S1.2", Id(2), 20m)]);
    }

    [Fact]
    public void A_story_whose_tasks_are_all_unassigned_has_no_owner()
    {
        AllocationResult result = Allocate(
            Pool(Person(1, 40m, "Angular")),
            Task("T1", "Angular", 8m, storyId: "S1.1"),
            Task("T2", "Cobol", 8m, storyId: "S1.2"));

        result.StoryOwners.Select(owner => owner.StoryId).ShouldBe(["S1.1"]);
    }

    [Fact]
    public void Owning_a_story_does_not_change_the_assignments_or_the_loads()
    {
        PoolAvailability pool = Pool(Person(1, 40m, "Angular"), Person(2, 40m, "Angular"));
        PlanTask[] grouped = [Task("T1", "Angular", 30m, storyId: "S1.1"), Task("T2", "Angular", 30m, storyId: "S1.1")];
        PlanTask[] spread = [Task("T1", "Angular", 30m, storyId: "S1.1"), Task("T2", "Angular", 30m, storyId: "S2.1")];

        AllocationResult together = Allocate(pool, grouped);
        AllocationResult apart = Allocate(pool, spread);

        apart.Assignments.ShouldBe(together.Assignments);
        apart.Loads.ShouldBe(together.Loads);
        together.Loads.Sum(load => load.AssignedHours).ShouldBe(60m);
    }
}
