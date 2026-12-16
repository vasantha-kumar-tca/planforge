using PlanForge.Agents.Abstractions.Allocation;
using PlanForge.Agents.Abstractions.Matching;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Abstractions.Risk;
using PlanForge.Agents.Allocation;
using PlanForge.Agents.Risk;
using PlanForge.Domain.ResourcePool;
using PlanForge.Infrastructure.Persistence.Seeding;
using PlanForge.Infrastructure.Tests.TestData;
using MemberId = PlanForge.Agents.Abstractions.Matching.MemberId;

namespace PlanForge.Infrastructure.Tests.Persistence;

/// <summary>
/// The Day 6 demo: the seeded team, planning the Harbourview sample requirements (Azure tenant, catalogue search,
/// overdue-loan report, tests), must show each recommendation without asking a model. The tasks are what a planner
/// would plausibly propose for that document; the allocation and the findings are the real, deterministic code.
/// </summary>
public sealed class SampleTeamRiskDemoTests
{
    private const int ProjectWeeks = 4;

    private readonly IReadOnlyList<TeamMemberProfile> _profiles = SampleTeam.CreateProfiles(TestPolicy.Standard, TestPolicy.Experience);
    private readonly RiskFindings _findings;

    public SampleTeamRiskDemoTests()
    {
        AllocationRequest input = new(
            [
                Task("T1", "Catalogue search index", "Elasticsearch", 3, 16m),
                Task("T2", "Host the services in the customer's Azure tenant", "Azure", 5, 20m),
                Task("T3", "Automated tests for loans and reservations", "Test Automation", 4, 12m),
            ],
            new PoolAvailability([.. _profiles.Select(ToAvailability)], []),
            new AllocationPolicy(CapacityCeiling: 0.8m, MinimumSplitHours: 4m, MaxTaskHours: 400m),
            ProjectWeeks,
            []);
        AllocationResult allocation = new PlanAllocator().Allocate(input);

        _findings = new PlanRiskAnalyzer().Analyse(new RiskAnalysisRequest(input, allocation, new RiskPolicy(95m, 3)));
    }

    [Fact]
    public void A_skill_nobody_on_the_team_holds_is_a_hire()
    {
        UnassignableTaskFinding finding = _findings.Unassignable.Single(task => task.TaskId == "T1");

        finding.Reason.ShouldBe(UnassignedReason.NoQualifiedMember);
        finding.UpskillCandidates.ShouldBeEmpty();
    }

    [Fact]
    public void A_skill_held_only_below_the_level_by_a_member_with_free_hours_is_an_upskill()
    {
        UnassignableTaskFinding finding = _findings.Unassignable.Single(task => task.TaskId == "T2");

        finding.Reason.ShouldBe(UnassignedReason.NoQualifiedMember);
        UpskillCandidate best = finding.UpskillCandidates[0];
        best.MemberId.ShouldBe(IdOf("Lukas Weber"));
        best.CurrentProficiency.ShouldBe(4);
        best.FreeHours.ShouldBeGreaterThanOrEqualTo(20m);
    }

    [Fact]
    public void A_skill_with_a_single_holder_who_takes_its_task_is_a_bus_factor()
    {
        BusFactorFinding finding = _findings.BusFactor.ShouldHaveSingleItem();

        finding.MemberId.ShouldBe(IdOf("Tomás García"));
        finding.TaskIds.ShouldBe(["T3"]);
    }

    private MemberId IdOf(string name) => ToMemberId(_profiles.ToList().FindIndex(profile => profile.Name == name));

    private static MemberId ToMemberId(int index) => new(new Guid(index + 1, 0, 0, new byte[8]));

    private MemberAvailability ToAvailability(TeamMemberProfile profile) =>
        new(
            ToMemberId(_profiles.ToList().IndexOf(profile)),
            [.. profile.Skills.Select(skill => new SkillLevel(skill.Name.Key, skill.Proficiency.Value))],
            profile.WeeklyCapacity.Hours,
            0m);

    private static PlanTask Task(string taskId, string title, string skill, int minimumProficiency, decimal hours) =>
        new(taskId, "S1.1", title, "Backend", skill, SkillName.ToKey(skill), minimumProficiency, hours, []);
}
