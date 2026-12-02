using ReqMapper.Agents.Abstractions.Matching;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Application.Helpers.Plans;
using ReqMapper.Application.Models.Plans;
using ReqMapper.Application.Tests.TestData;

namespace ReqMapper.Application.Tests.Helpers.Plans;

public sealed class TaskStatusClassifierTests
{
    private static readonly MemberId _member = new(PlanVersionBuilder.MemberId);

    [Fact]
    public void A_task_with_an_assignment_is_assigned_and_has_no_reason()
    {
        var allocation = new AllocationResult([new Assignment("T1", _member, 20m)], [], [], []);

        ClassifiedTask result = TaskStatusClassifier.Classify(PlanVersionBuilder.Task("T1", 20m), allocation);

        result.Status.ShouldBe(PlanTaskStatus.Assigned);
        result.Assignments.ShouldHaveSingleItem().Hours.ShouldBe(20m);
        result.UnassignedReason.ShouldBeNull();
    }

    [Fact]
    public void A_task_nobody_is_qualified_for_is_a_skill_gap()
    {
        var allocation = new AllocationResult([], [new UnassignedTask("T1", UnassignedReason.NoQualifiedMember)], [], []);

        ClassifiedTask result = TaskStatusClassifier.Classify(PlanVersionBuilder.Task("T1", 20m), allocation);

        result.Status.ShouldBe(PlanTaskStatus.SkillGap);
        result.UnassignedReason.ShouldBe(UnassignedReason.NoQualifiedMember);
    }

    [Fact]
    public void A_task_with_no_capacity_left_is_unassigned()
    {
        var allocation = new AllocationResult([], [new UnassignedTask("T1", UnassignedReason.InsufficientCapacity)], [], []);

        TaskStatusClassifier.Classify(PlanVersionBuilder.Task("T1", 20m), allocation).Status.ShouldBe(PlanTaskStatus.Unassigned);
    }

    [Fact]
    public void A_task_the_allocation_does_not_mention_is_unassigned()
    {
        var allocation = new AllocationResult([], [], [], []);

        TaskStatusClassifier.Classify(PlanVersionBuilder.Task("T1", 20m), allocation).Status.ShouldBe(PlanTaskStatus.Unassigned);
    }
}
