using PlanForge.Agents.Abstractions.Matching;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Application.Helpers.Plans;
using PlanForge.Application.Models.Plans;
using PlanForge.Application.Tests.TestData;

namespace PlanForge.Application.Tests.Helpers.Plans;

public sealed class PlanRollupCalculatorTests
{
    private static readonly MemberId _asha = new(Guid.Parse("00000000-0000-4000-8000-00000000000a"));
    private static readonly MemberId _ben = new(Guid.Parse("00000000-0000-4000-8000-00000000000b"));
    private static readonly Dictionary<Guid, string> _names = new() { [_asha.Value] = "Asha", [_ben.Value] = "Ben" };

    [Fact]
    public void An_empty_set_is_all_zeros()
    {
        PlanRollupCalculator.Rollup([]).ShouldBe(new PlanRollupResponse(0, 0m, 0m, 0m, 0m, 0, 0));
    }

    [Fact]
    public void The_three_hour_figures_add_up_to_the_estimate_and_never_overlap()
    {
        List<ClassifiedTask> tasks =
        [
            Classified("T1", 20m, PlanTaskStatus.Assigned),
            Classified("T2", 10m, PlanTaskStatus.SkillGap),
            Classified("T3", 5m, PlanTaskStatus.Unassigned),
            Classified("T4", 2.5m, PlanTaskStatus.Unassigned),
        ];

        PlanRollupResponse rollup = PlanRollupCalculator.Rollup(tasks);

        rollup.ShouldBe(new PlanRollupResponse(4, 37.5m, 20m, 7.5m, 10m, 2, 1));
        rollup.EstimatedHours.ShouldBe(rollup.AssignedHours + rollup.UnassignedHours + rollup.SkillGapHours);
    }

    [Fact]
    public void People_are_ordered_by_hours_then_name_then_id_and_include_owners_without_hours()
    {
        var carl = new MemberId(Guid.Parse("00000000-0000-4000-8000-00000000000c"));
        List<ClassifiedTask> tasks =
        [
            Classified("T1", 10m, PlanTaskStatus.Assigned, new Assignment("T1", _ben, 5m), new Assignment("T1", _asha, 5m)),
            Classified("T2", 4m, PlanTaskStatus.Assigned, new Assignment("T2", _ben, 4m)),
        ];

        IReadOnlyList<NodePersonResponse> people = PlanRollupCalculator.People(
            tasks, [new StoryOwner("S1.1", carl, 0m), new StoryOwner("S1.2", _ben, 9m)], _names);

        people.ShouldBe(
        [
            new NodePersonResponse(_ben.Value, "Ben", 9m, 1),
            new NodePersonResponse(_asha.Value, "Asha", 5m, 0),
            new NodePersonResponse(carl.Value, null, 0m, 1),
        ]);
    }

    private static ClassifiedTask Classified(string taskId, decimal hours, PlanTaskStatus status, params Assignment[] assignments) =>
        new(PlanVersionBuilder.Task(taskId, hours), status, assignments, null);
}
