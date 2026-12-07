using ReqMapper.Agents.Abstractions.Matching;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Agents.Abstractions.Risk;
using ReqMapper.Application.Contracts.Models.Plans;
using ReqMapper.Application.Helpers.Plans;
using ReqMapper.Application.Models.Plans;
using ReqMapper.Application.Tests.TestData;

namespace ReqMapper.Application.Tests.Helpers.Plans;

public sealed class PlanVersionComparerTests
{
    private static readonly Guid _asha = PlanVersionBuilder.MemberId;
    private static readonly Guid _ben = PlanVersionBuilder.OtherMemberId;
    private static readonly RiskFindings _none = PlanRiskFinderBuilder.NoFindings;

    private static readonly Dictionary<Guid, string> _names = new() { [_asha] = "Asha", [_ben] = "Ben" };

    private readonly PlanContent _base = PlanVersionBuilder.WithOtherMember(PlanVersionBuilder.First()).Content;

    [Fact]
    public void Identical_contents_give_no_task_changes_and_no_risk_changes()
    {
        PlanVersionChanges changes = Compare(_base, _none, _base, _none);

        changes.Tasks.ShouldBeEmpty();
        changes.RisksAdded.ShouldBeEmpty();
        changes.RisksRemoved.ShouldBeEmpty();
    }

    [Fact]
    public void A_task_moved_to_another_person_lists_both_sides()
    {
        PlanContent moved = WithAssignments(_base, new Assignment("T1", new MemberId(_ben), 20m));

        TaskChangeResponse task = Compare(_base, _none, moved, _none).Tasks.ShouldHaveSingleItem();

        task.TaskId.ShouldBe("T1");
        task.Title.ShouldBe("Task T1");
        task.FromEstimatedHours.ShouldBe(20m);
        task.ToEstimatedHours.ShouldBe(20m);
        task.FromAssignments.ShouldBe([new TaskAssignmentResponse(_asha, "Asha", 20m)]);
        task.ToAssignments.ShouldBe([new TaskAssignmentResponse(_ben, "Ben", 20m)]);
    }

    [Fact]
    public void A_re_estimated_task_lists_the_new_hours()
    {
        PlanContent estimated = _base with { Tasks = [.. _base.Tasks.Select(task => task.TaskId == "T1" ? task with { EstimatedHours = 30m } : task)] };

        TaskChangeResponse task = Compare(_base, _none, estimated, _none).Tasks.ShouldHaveSingleItem();

        task.FromEstimatedHours.ShouldBe(20m);
        task.ToEstimatedHours.ShouldBe(30m);
    }

    [Fact]
    public void A_task_split_between_two_people_is_a_change_whatever_the_order_of_the_split()
    {
        PlanContent split = WithAssignments(_base, new Assignment("T1", new MemberId(_ben), 8m), new Assignment("T1", new MemberId(_asha), 12m));
        PlanContent sameSplitReordered = WithAssignments(_base, new Assignment("T1", new MemberId(_asha), 12m), new Assignment("T1", new MemberId(_ben), 8m));

        TaskChangeResponse task = Compare(_base, _none, split, _none).Tasks.ShouldHaveSingleItem();

        task.ToAssignments.Count.ShouldBe(2);
        Compare(split, _none, sameSplitReordered, _none).Tasks.ShouldBeEmpty();
    }

    [Fact]
    public void A_task_in_one_version_only_has_zero_hours_and_no_assignments_on_the_missing_side()
    {
        PlanContent added = _base with { Tasks = [.. _base.Tasks, PlanVersionBuilder.Task("T9", 12m)] };

        TaskChangeResponse addedTask = Compare(_base, _none, added, _none).Tasks.ShouldHaveSingleItem();
        TaskChangeResponse removedTask = Compare(added, _none, _base, _none).Tasks.ShouldHaveSingleItem();

        addedTask.TaskId.ShouldBe("T9");
        addedTask.FromEstimatedHours.ShouldBe(0m);
        addedTask.FromAssignments.ShouldBeEmpty();
        addedTask.ToEstimatedHours.ShouldBe(12m);
        removedTask.TaskId.ShouldBe("T9");
        removedTask.FromEstimatedHours.ShouldBe(12m);
        removedTask.ToEstimatedHours.ShouldBe(0m);
    }

    [Fact]
    public void Hours_per_person_show_both_sides_and_the_difference_ordered_by_its_size()
    {
        PlanContent moved = WithLoads(_base, (_asha, 5m), (_ben, 15m));

        IReadOnlyList<MemberHoursComparisonResponse> members = Compare(_base, _none, moved, _none).Members;

        members.ShouldBe(
        [
            new MemberHoursComparisonResponse(_asha, "Asha", 20m, 5m, -15m),
            new MemberHoursComparisonResponse(_ben, "Ben", 0m, 15m, 15m),
        ]);
    }

    [Fact]
    public void A_member_with_no_hours_on_either_side_is_not_listed_and_one_who_changed_nothing_still_is()
    {
        IReadOnlyList<MemberHoursComparisonResponse> members = Compare(_base, _none, _base, _none).Members;

        members.ShouldHaveSingleItem().ShouldBe(new MemberHoursComparisonResponse(_asha, "Asha", 20m, 20m, 0m));
    }

    [Fact]
    public void A_member_only_in_the_older_pool_is_listed_and_a_deleted_member_has_no_name()
    {
        Guid former = Guid.NewGuid();
        PlanContent withFormer = WithLoads(_base, (_asha, 20m), (former, 8m));
        PlanContent withoutFormer = WithLoads(_base, (_asha, 20m));

        IReadOnlyList<MemberHoursComparisonResponse> members = Compare(withFormer, _none, withoutFormer, _none).Members;

        members[0].ShouldBe(new MemberHoursComparisonResponse(former, null, 8m, 0m, -8m));
        members[1].MemberName.ShouldBe("Asha");
    }

    [Fact]
    public void Equal_differences_are_ordered_by_name()
    {
        PlanContent after = WithLoads(_base, (_asha, 22m), (_ben, 2m));
        PlanContent before = WithLoads(_base, (_asha, 20m), (_ben, 0m));

        Compare(before, _none, after, _none).Members.Select(member => member.MemberName).ShouldBe(["Asha", "Ben"]);
    }

    [Fact]
    public void A_risk_is_added_or_removed_by_what_it_is_about_not_by_its_finding_id()
    {
        var member = new MemberId(_asha);
        RiskFindings before = new(
            [new UnassignableTaskFinding("U1", "T2", UnassignedReason.NoQualifiedMember, [])],
            [new OverloadFinding("O1", member, 95m, 100m)],
            [new BusFactorFinding("B1", "C#", member, ["T1"])],
            [new BottleneckFinding("K1", "T1", ["T2", "T3"], BottleneckCause.SingleQualifiedMember, [member])]);
        RiskFindings after = new(
            [new UnassignableTaskFinding("U7", "T2", UnassignedReason.NoQualifiedMember, []), new UnassignableTaskFinding("U8", "T3", UnassignedReason.InsufficientCapacity, [])],
            [],
            [new BusFactorFinding("B5", "C#", member, ["T1"])],
            []);

        PlanVersionChanges changes = Compare(_base, before, _base, after);

        changes.RisksAdded.ShouldBe([new RiskChangeResponse("unassignable", "T3", "Task T3", null, null, null)]);
        changes.RisksRemoved.ShouldBe(
        [
            new RiskChangeResponse("overloaded", null, null, _asha, "Asha", null),
            new RiskChangeResponse("bottleneck", "T1", "Task T1", null, null, null),
        ]);
    }

    [Fact]
    public void A_bus_factor_risk_names_the_skill_and_the_person()
    {
        RiskFindings after = new([], [], [new BusFactorFinding("B1", "C#", new MemberId(_ben), ["T1"])], []);

        RiskChangeResponse added = Compare(_base, _none, _base, after).RisksAdded.ShouldHaveSingleItem();

        added.ShouldBe(new RiskChangeResponse("busFactor", null, null, _ben, "Ben", "C#"));
    }

    private static PlanVersionChanges Compare(PlanContent from, RiskFindings fromRisks, PlanContent to, RiskFindings toRisks) =>
        PlanVersionComparer.Compare(from, fromRisks, to, toRisks, _names);

    private static PlanContent WithAssignments(PlanContent content, params Assignment[] assignments) =>
        content with { Allocation = content.Allocation with { Assignments = assignments } };

    private static PlanContent WithLoads(PlanContent content, params (Guid MemberId, decimal Hours)[] loads) =>
        content with { Allocation = content.Allocation with { Loads = [.. loads.Select(load => new MemberLoad(new MemberId(load.MemberId), 100m, load.Hours))] } };
}
