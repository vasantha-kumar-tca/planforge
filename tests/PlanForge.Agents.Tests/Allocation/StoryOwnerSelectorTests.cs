using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Allocation;
using static PlanForge.Agents.Tests.TestData.AllocationBuilder;

namespace PlanForge.Agents.Tests.Allocation;

public sealed class StoryOwnerSelectorTests
{
    private static IReadOnlyList<StoryOwner> Select(PlanTask[] tasks, params Assignment[] assignments) =>
        StoryOwnerSelector.Select(tasks, assignments);

    private static PlanTask InStory(string taskId, string storyId) => Task(taskId, "Angular", 10m, storyId: storyId);

    [Fact]
    public void A_story_with_one_assigned_task_is_owned_by_its_assignee()
    {
        IReadOnlyList<StoryOwner> owners = Select([InStory("T1", "S1.1")], new Assignment("T1", Id(2), 10m));

        owners.ShouldBe([new StoryOwner("S1.1", Id(2), 10m)]);
    }

    [Fact]
    public void A_story_with_no_assigned_task_has_no_owner()
    {
        Select([InStory("T1", "S1.1"), InStory("T2", "S1.2")], new Assignment("T1", Id(1), 10m))
            .Select(owner => owner.StoryId).ShouldBe(["S1.1"]);
    }

    [Fact]
    public void A_plan_with_no_assignments_has_no_owners()
    {
        Select([InStory("T1", "S1.1")]).ShouldBeEmpty();
    }

    [Fact]
    public void The_member_with_the_most_hours_in_the_story_owns_it()
    {
        IReadOnlyList<StoryOwner> owners = Select(
            [InStory("T1", "S1.1"), InStory("T2", "S1.1"), InStory("T3", "S1.1")],
            new Assignment("T1", Id(1), 10m),
            new Assignment("T2", Id(2), 12m),
            new Assignment("T3", Id(1), 1m));

        owners.ShouldBe([new StoryOwner("S1.1", Id(2), 12m)]);
    }

    [Fact]
    public void The_hours_of_a_split_task_count_for_each_member()
    {
        IReadOnlyList<StoryOwner> owners = Select(
            [InStory("T1", "S1.1")], new Assignment("T1", Id(1), 6m), new Assignment("T1", Id(2), 4m));

        owners.ShouldBe([new StoryOwner("S1.1", Id(1), 6m)]);
    }

    [Fact]
    public void Hours_in_other_stories_do_not_count_for_the_owner_of_a_story()
    {
        IReadOnlyList<StoryOwner> owners = Select(
            [InStory("T1", "S1.1"), InStory("T2", "S1.2")],
            new Assignment("T1", Id(1), 5m),
            new Assignment("T2", Id(2), 30m));

        owners.ShouldBe([new StoryOwner("S1.1", Id(1), 5m), new StoryOwner("S1.2", Id(2), 30m)]);
    }

    [Fact]
    public void On_equal_hours_the_member_with_more_tasks_in_the_story_owns_it()
    {
        IReadOnlyList<StoryOwner> owners = Select(
            [InStory("T1", "S1.1"), InStory("T2", "S1.1"), InStory("T3", "S1.1")],
            new Assignment("T1", Id(1), 10m),
            new Assignment("T2", Id(2), 5m),
            new Assignment("T3", Id(2), 5m));

        owners.ShouldBe([new StoryOwner("S1.1", Id(2), 10m)]);
    }

    [Fact]
    public void On_equal_hours_and_tasks_the_lowest_member_id_owns_the_story()
    {
        IReadOnlyList<StoryOwner> owners = Select(
            [InStory("T1", "S1.1"), InStory("T2", "S1.1")],
            new Assignment("T1", Id(9), 10m),
            new Assignment("T2", Id(3), 10m));

        owners.ShouldBe([new StoryOwner("S1.1", Id(3), 10m)]);
    }

    [Fact]
    public void A_tie_on_hours_is_decided_by_exact_decimal_hours()
    {
        IReadOnlyList<StoryOwner> owners = Select(
            [InStory("T1", "S1.1"), InStory("T2", "S1.1")],
            new Assignment("T1", Id(1), 10m),
            new Assignment("T2", Id(2), 10.25m));

        owners.ShouldBe([new StoryOwner("S1.1", Id(2), 10.25m)]);
    }

    [Fact]
    public void Owners_are_listed_in_story_id_order_whatever_the_input_order()
    {
        PlanTask[] tasks = [InStory("T1", "S2.1"), InStory("T2", "S1.1"), InStory("T3", "S1.2")];
        Assignment[] assignments = [new("T1", Id(1), 10m), new("T2", Id(2), 10m), new("T3", Id(3), 10m)];

        IReadOnlyList<StoryOwner> forward = Select(tasks, assignments);
        IReadOnlyList<StoryOwner> reversed = Select([.. tasks.Reverse()], [.. assignments.Reverse()]);

        forward.Select(owner => owner.StoryId).ShouldBe(["S1.1", "S1.2", "S2.1"]);
        reversed.ShouldBe(forward);
    }

    [Fact]
    public void The_owner_does_not_depend_on_the_order_of_the_assignments_when_all_tie()
    {
        PlanTask[] tasks = [InStory("T1", "S1.1"), InStory("T2", "S1.1")];
        Assignment[] assignments = [new("T1", Id(5), 10m), new("T2", Id(4), 10m)];

        Select(tasks, assignments).ShouldBe(Select(tasks, [.. assignments.Reverse()]));
    }
}
