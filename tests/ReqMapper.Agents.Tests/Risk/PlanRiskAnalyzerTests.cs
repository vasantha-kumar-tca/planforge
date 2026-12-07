using System.Text.Json;
using ReqMapper.Agents.Abstractions.Allocation;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Agents.Abstractions.Risk;
using ReqMapper.Agents.Risk;
using ReqMapper.Agents.Tests.TestData;
using static ReqMapper.Agents.Tests.TestData.AllocationBuilder;
using static ReqMapper.Agents.Tests.TestData.PoolBuilder;
using static ReqMapper.Agents.Tests.TestData.RiskBuilder;

namespace ReqMapper.Agents.Tests.Risk;

public sealed class PlanRiskAnalyzerTests
{
    [Theory]
    [InlineData(95, true)]
    [InlineData(94.9, false)]
    public void A_member_is_overloaded_at_the_threshold_and_not_below_it(double assignedHours, bool overloaded)
    {
        AllocationRequest input = Request(Pool(Person(1, 100m, "X")), Task("T1", "X", (decimal)assignedHours));

        RiskFindings findings = Analyse(input);

        findings.Overloaded.Count.ShouldBe(overloaded ? 1 : 0);
    }

    [Fact]
    public void An_overload_finding_carries_the_member_and_their_hours()
    {
        RiskFindings findings = Analyse(Request(Pool(Person(1, 100m, "X")), Task("T1", "X", 96m)));

        findings.Overloaded.ShouldHaveSingleItem().ShouldBe(new OverloadFinding("R1", Id(1), 96m, 100m));
    }

    [Fact]
    public void A_member_with_no_available_hours_is_never_overloaded()
    {
        RiskFindings findings = Analyse(Request(Pool(Person(1, 0m, "X"), Person(2, 40m, "X")), Task("T1", "X", 10m)));

        findings.Overloaded.ShouldBeEmpty();
    }

    [Fact]
    public void The_overload_threshold_comes_from_the_policy()
    {
        AllocationRequest input = Request(Pool(Person(1, 100m, "X")), Task("T1", "X", 50m));

        Analyse(input, new RiskPolicy(50m, 3)).Overloaded.Count.ShouldBe(1);
        Analyse(input, new RiskPolicy(51m, 3)).Overloaded.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(3, true)]
    [InlineData(2, false)]
    public void A_task_with_enough_dependants_and_one_holder_is_a_bottleneck(int dependants, bool bottleneck)
    {
        List<PlanTask> tasks = [Task("T1", "X", 4m)];
        tasks.AddRange(Enumerable.Range(2, dependants).Select(number => Task($"T{number}", "X", 4m).DependingOn("T1")));
        AllocationRequest input = new(tasks, Pool(Person(1, 100m, "X")), Policy, Weeks, []);

        BottleneckFinding[] found = [.. Analyse(input).Bottlenecks];

        found.Length.ShouldBe(bottleneck ? 1 : 0);
        if (bottleneck)
        {
            found[0].TaskId.ShouldBe("T1");
            found[0].Cause.ShouldBe(BottleneckCause.SingleQualifiedMember);
            found[0].MemberIds.ShouldBe([Id(1)]);
            found[0].DependantTaskIds.ShouldBe(["T2", "T3", "T4"]);
        }
    }

    [Fact]
    public void A_task_with_many_dependants_and_several_holders_who_are_not_overloaded_is_no_bottleneck()
    {
        AllocationRequest input = Request(
            Pool(Person(1, 100m, "X"), Person(2, 100m, "X")),
            Task("T1", "X", 4m),
            Task("T2", "X", 4m).DependingOn("T1"),
            Task("T3", "X", 4m).DependingOn("T1"),
            Task("T4", "X", 4m).DependingOn("T1"));

        Analyse(input).Bottlenecks.ShouldBeEmpty();
    }

    [Fact]
    public void An_overloaded_assignee_makes_a_task_with_many_dependants_a_bottleneck()
    {
        RiskFindings findings = DemoPlan.Findings;

        BottleneckFinding bottleneck = findings.Bottlenecks.ShouldHaveSingleItem();
        bottleneck.TaskId.ShouldBe("T1");
        bottleneck.Cause.ShouldBe(BottleneckCause.OverloadedAssignee);
        bottleneck.MemberIds.ShouldBe([Id(1)]);
    }

    [Fact]
    public void A_skill_with_one_holder_is_a_bus_factor_for_that_person_and_their_tasks()
    {
        RiskFindings findings = Analyse(Request(
            Pool(Person(1, 100m, "X", "Y"), Person(2, 100m, "Y")), Task("T1", "X", 4m), Task("T2", "X", 4m), Task("T3", "Y", 4m)));

        BusFactorFinding finding = findings.BusFactor.ShouldHaveSingleItem();
        finding.SkillKey.ShouldBe(Key("X"));
        finding.MemberId.ShouldBe(Id(1));
        finding.TaskIds.ShouldBe(["T1", "T2"]);
    }

    [Fact]
    public void Alias_holders_count_and_aliases_share_one_bus_factor_finding()
    {
        AllocationRequest input = new(
            [Task("T1", "X", 4m), Task("T2", "Y", 4m)],
            Pool([Group("X", "Y")], Person(1, 100m, "Y")),
            Policy,
            Weeks,
            []);

        BusFactorFinding finding = Analyse(input).BusFactor.ShouldHaveSingleItem();

        finding.SkillKey.ShouldBe(Key("X"));
        finding.TaskIds.ShouldBe(["T1", "T2"]);
    }

    [Fact]
    public void A_skill_two_members_hold_is_no_bus_factor()
    {
        Analyse(Request(Pool(Person(1, 100m, "X"), Person(2, 100m, "X")), Task("T1", "X", 4m))).BusFactor.ShouldBeEmpty();
    }

    [Fact]
    public void An_unassigned_task_is_only_unassignable_never_a_bus_factor_or_bottleneck()
    {
        AllocationRequest input = Request(
            Pool(Person(1, 100m, "X")),
            Task("T1", "W", 4m),
            Task("T2", "X", 4m).DependingOn("T1"),
            Task("T3", "X", 4m).DependingOn("T1"),
            Task("T4", "X", 4m).DependingOn("T1"));

        RiskFindings findings = Analyse(input);

        findings.Unassignable.ShouldHaveSingleItem().TaskId.ShouldBe("T1");
        findings.Bottlenecks.ShouldBeEmpty();
        findings.BusFactor.ShouldHaveSingleItem().TaskIds.ShouldBe(["T2", "T3", "T4"]);
    }

    [Fact]
    public void Findings_are_numbered_in_a_fixed_order_across_the_four_kinds()
    {
        RiskFindings findings = DemoPlan.Findings;

        findings.Unassignable.Select(f => (f.FindingId, f.TaskId)).ShouldBe([("R1", "TW"), ("R2", "TP")]);
        findings.Overloaded.Select(f => f.FindingId).ShouldBe(["R3"]);
        findings.BusFactor.Select(f => (f.FindingId, f.SkillKey)).ShouldBe([("R4", Key("Y")), ("R5", Key("Z"))]);
        findings.Bottlenecks.Select(f => f.FindingId).ShouldBe(["R6"]);
    }

    [Fact]
    public void The_same_request_gives_the_same_findings()
    {
        JsonSerializer.Serialize(Analyse(DemoPlan.Input)).ShouldBe(JsonSerializer.Serialize(DemoPlan.Findings));
    }

    [Fact]
    public void Upskill_candidates_hold_the_skill_below_the_level_with_enough_free_hours_best_first()
    {
        AllocationRequest input = Request(
            Pool(
                Person(1, 40m, 0m, ("X", 2)),
                Person(2, 40m, 0m, ("X", 1)),
                Person(3, 10m, 0m, ("X", 2)),
                Person(4, 40m, 0m, ("X", 2)),
                Person(5, 40m, 0m, ("Y", 2))),
            Task("T1", "X", 20m, minimumProficiency: 3));

        UnassignableTaskFinding finding = Analyse(input).Unassignable.ShouldHaveSingleItem();

        finding.Reason.ShouldBe(UnassignedReason.NoQualifiedMember);
        finding.UpskillCandidates.ShouldBe([new UpskillCandidate(Id(1), 2, 40m), new UpskillCandidate(Id(4), 2, 40m), new UpskillCandidate(Id(2), 1, 40m)]);
    }

    [Fact]
    public void More_free_hours_win_a_tie_on_proficiency()
    {
        AllocationRequest input = Request(
            Pool(Person(1, 30m, 0m, ("X", 2)), Person(2, 40m, 0m, ("X", 2))), Task("T1", "X", 20m, minimumProficiency: 3));

        Analyse(input).Unassignable.Single().UpskillCandidates.Select(c => c.MemberId).ShouldBe([Id(2), Id(1)]);
    }

    [Fact]
    public void Free_hours_are_what_the_plan_has_not_assigned()
    {
        AllocationRequest input = Request(
            Pool(Person(1, 40m, 0m, ("X", 2), ("Y", 3))), Task("T0", "Y", 30m), Task("T1", "X", 20m, minimumProficiency: 3));

        Analyse(input).Unassignable.Single().UpskillCandidates.ShouldBeEmpty();
    }

    [Fact]
    public void An_alias_holder_below_the_level_is_a_candidate()
    {
        AllocationRequest input = new(
            [Task("T1", "X", 10m, minimumProficiency: 3)],
            Pool([Group("X", "Y")], Person(1, 40m, 0m, ("Y", 2))),
            Policy,
            Weeks,
            []);

        Analyse(input).Unassignable.Single().UpskillCandidates.ShouldBe([new UpskillCandidate(Id(1), 2, 40m)]);
    }

    [Fact]
    public void A_task_short_of_capacity_lists_members_below_the_level_as_candidates()
    {
        AllocationRequest input = Request(
            Pool(Person(1, 10m, 0m, ("X", 3)), Person(2, 40m, 0m, ("X", 2))), Task("T1", "X", 20m, minimumProficiency: 3));

        UnassignableTaskFinding finding = Analyse(input).Unassignable.ShouldHaveSingleItem();

        finding.Reason.ShouldBe(UnassignedReason.InsufficientCapacity);
        finding.UpskillCandidates.ShouldBe([new UpskillCandidate(Id(2), 2, 40m)]);
    }

    [Fact]
    public void A_pin_caused_unassigned_task_gets_no_candidates()
    {
        UnassignableTaskFinding finding = DemoPlan.Findings.Unassignable.Single(f => f.TaskId == "TP");

        finding.Reason.ShouldBe(UnassignedReason.PinnedMemberNotQualified);
        finding.UpskillCandidates.ShouldBeEmpty();
    }

    [Fact]
    public void A_task_nobody_below_the_level_can_take_has_an_empty_candidate_list()
    {
        UnassignableTaskFinding finding = Analyse(Request(Pool(Person(1, 40m, "Y")), Task("T1", "X", 10m))).Unassignable.ShouldHaveSingleItem();

        finding.UpskillCandidates.ShouldBeEmpty();
    }

    [Fact]
    public void A_plan_without_problems_has_empty_findings()
    {
        RiskFindings findings = Analyse(Request(Pool(Person(1, 100m, "X"), Person(2, 100m, "X")), Task("T1", "X", 10m)));

        findings.IsEmpty.ShouldBeTrue();
    }

    [Theory]
    [InlineData(0, 3)]
    [InlineData(100.1, 3)]
    [InlineData(95, 0)]
    public void A_policy_out_of_range_is_rejected(double threshold, int dependants)
    {
        AllocationRequest input = Request(Pool(Person(1, 100m, "X")), Task("T1", "X", 10m));

        Should.Throw<ArgumentException>(() => Analyse(input, new RiskPolicy((decimal)threshold, dependants)));
    }

    [Fact]
    public void An_invalid_allocation_input_is_rejected()
    {
        AllocationRequest input = Request(Pool(Person(1, 100m, "X")), Task("T1", "X", 10m), Task("T1", "X", 10m));
        AllocationResult allocation = new([], [], [], []);

        Should.Throw<ArgumentException>(() => new PlanRiskAnalyzer().Analyse(new RiskAnalysisRequest(input, allocation, DefaultPolicy)));
    }
}
