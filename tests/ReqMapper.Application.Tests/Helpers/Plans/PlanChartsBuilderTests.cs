using ReqMapper.Agents.Abstractions.Matching;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Application.Contracts.Models.Plans;
using ReqMapper.Application.Helpers.Plans;
using ReqMapper.Application.Models.Plans;
using ReqMapper.Application.Tests.TestData;

namespace ReqMapper.Application.Tests.Helpers.Plans;

public sealed class PlanChartsBuilderTests
{
    private static readonly Dictionary<Guid, string> _names = new() { [PlanVersionBuilder.MemberId] = "Asha" };
    private readonly PlanContent _content = PlanVersionBuilder.First().Content;

    [Fact]
    public void Hours_by_epic_split_assigned_unassigned_and_skill_gap_in_epic_order()
    {
        PlanChartsResponse charts = Build(PlanBreakdownFilter.None);

        charts.HoursByEpic.ShouldBe(
        [
            new HoursSplitRowResponse("E1", "Invoicing", 20m, 0m, 10m, 30m),
            new HoursSplitRowResponse("E2", "Reporting", 0m, 5m, 0m, 5m),
        ]);
    }

    [Fact]
    public void Hours_by_layer_and_by_skill_come_biggest_first()
    {
        PlanChartsResponse charts = Build(PlanBreakdownFilter.None);

        charts.HoursByLayer.ShouldBe(
        [
            new HoursSplitRowResponse("Backend", "Backend", 20m, 5m, 0m, 25m),
            new HoursSplitRowResponse("Frontend", "Frontend", 0m, 0m, 10m, 10m),
        ]);
        charts.HoursBySkill.ShouldHaveSingleItem().TotalHours.ShouldBe(35m);
    }

    [Fact]
    public void Rows_with_equal_hours_are_ordered_by_label()
    {
        List<ClassifiedTask> tasks =
        [
            new(PlanVersionBuilder.Task("T1", 10m, "Zeta"), PlanTaskStatus.Unassigned, [], null),
            new(PlanVersionBuilder.Task("T2", 10m, "alpha"), PlanTaskStatus.Unassigned, [], null),
        ];

        PlanChartsResponse charts = PlanChartsBuilder.Build(_content, tasks, _names);

        charts.HoursByLayer.Select(row => row.Label).ShouldBe(["alpha", "Zeta"]);
    }

    [Fact]
    public void A_filter_leaves_out_groups_without_a_matching_task_and_counts_matching_hours_only()
    {
        PlanChartsResponse charts = Build(new PlanBreakdownFilter(null, null, null, PlanTaskStatus.SkillGap));

        charts.HoursByEpic.ShouldHaveSingleItem().ShouldBe(new HoursSplitRowResponse("E1", "Invoicing", 0m, 0m, 10m, 10m));
        charts.HoursByLayer.ShouldHaveSingleItem().Key.ShouldBe("Frontend");
        PersonLoadResponse load = charts.PeopleLoad.ShouldHaveSingleItem();
        load.AssignedHours.ShouldBe(0m);
        load.AvailableHours.ShouldBe(PlanVersionBuilder.AvailableHours);
    }

    [Fact]
    public void People_load_has_every_pool_member_with_the_percentage_of_all_available_hours()
    {
        PersonLoadResponse load = Build(PlanBreakdownFilter.None).PeopleLoad.ShouldHaveSingleItem();

        load.ShouldBe(new PersonLoadResponse(PlanVersionBuilder.MemberId, "Asha", 20m, PlanVersionBuilder.AvailableHours, 7.8m));
    }

    [Fact]
    public void People_load_is_ordered_by_assigned_hours_then_name_with_a_deleted_member_after_named_ones()
    {
        Guid busy = Guid.Parse("00000000-0000-4000-8000-0000000000b1");
        Guid gone = Guid.Parse("00000000-0000-4000-8000-0000000000b2");
        PlanContent content = _content with
        {
            Pool = new PoolAvailability(
            [
                .. _content.Pool.Members,
                new MemberAvailability(new MemberId(busy), [], 40m, 0m),
                new MemberAvailability(new MemberId(gone), [], 40m, 0m),
            ], []),
            Allocation = _content.Allocation with
            {
                Loads = [.. _content.Allocation.Loads, new MemberLoad(new MemberId(busy), 100m, 30m)],
            },
        };
        List<ClassifiedTask> tasks =
        [
            new(PlanVersionBuilder.Task("T1", 30m), PlanTaskStatus.Assigned, [new Assignment("T1", new MemberId(busy), 30m)], null),
        ];
        Dictionary<Guid, string> names = new() { [PlanVersionBuilder.MemberId] = "Asha", [busy] = "Bo" };

        PlanChartsResponse charts = PlanChartsBuilder.Build(content, tasks, names);

        charts.PeopleLoad.Select(load => load.MemberName).ShouldBe(["Bo", "Asha", null]);
        charts.PeopleLoad[2].UtilisationPercent.ShouldBeNull();
    }

    private PlanChartsResponse Build(PlanBreakdownFilter filter)
    {
        List<ClassifiedTask> classified = [.. _content.Tasks.Select(task => TaskStatusClassifier.Classify(task, _content.Allocation))];
        return PlanChartsBuilder.Build(_content, PlanTaskMatcher.InScope(_content, classified, filter), _names);
    }
}
