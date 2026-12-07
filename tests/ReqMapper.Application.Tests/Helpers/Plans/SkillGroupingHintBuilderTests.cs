using ReqMapper.Agents.Abstractions.Matching;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Application.Contracts.Models.Plans;
using ReqMapper.Application.Helpers.Plans;
using ReqMapper.Application.Tests.TestData;
using ReqMapper.Domain.SkillAliases;

namespace ReqMapper.Application.Tests.Helpers.Plans;

public sealed class SkillGroupingHintBuilderTests
{
    private static readonly MemberId _priya = new(Guid.Parse("aaaaaaaa-0000-4000-8000-000000000001"));
    private static readonly MemberId _rahul = new(Guid.Parse("bbbbbbbb-0000-4000-8000-000000000002"));

    // T1 needs .NET at 5. The default members hold .NET at 4 (too low) and C# at 5, so nobody qualifies
    // directly; a Suggested group that also names C# would let the C# holder qualify.
    private static PlanContent Content(
        UnassignedReason reason = UnassignedReason.NoQualifiedMember,
        string taskSkill = ".NET",
        IReadOnlyList<MemberAvailability>? members = null) =>
        new(
            PlanningUpdates.Blueprint,
            [new PlanEpic("E1", "Invoicing", null)],
            [new PlanStory("S1.1", "E1", "Invoice entry", null)],
            [new PlanTask("T1", "S1.1", "Build the API", "Backend", taskSkill, taskSkill, 5, 10m, [])],
            new AllocationResult(
                [],
                [new UnassignedTask("T1", reason)],
                (members ?? DefaultMembers).Select(member => new MemberLoad(member.MemberId, 100m, 0m)).ToList(),
                []),
            new PoolAvailability(members ?? DefaultMembers, []),
            PlanningUpdates.Policy,
            8);

    private static IReadOnlyList<MemberAvailability> DefaultMembers =>
    [
        new(_priya, [new SkillLevel(".NET", 4)], 40m, 0m),
        new(_rahul, [new SkillLevel("C#", 5)], 40m, 0m),
    ];

    private static SkillAliasGroup Suggested(string canonical, params string[] aliases) =>
        SkillAliasGroup.Suggest(ProjectBuilder.Owner, AliasGroupDefinition.Create(canonical, aliases).Value, ProjectBuilder.Now);

    [Fact]
    public void A_suggested_group_that_would_qualify_a_member_is_reported()
    {
        IReadOnlyDictionary<string, string> hints = SkillGroupingHintBuilder.Hints(
            Content(), [Suggested(".NET", "C#", "ASP.NET Core")]);

        hints.ShouldHaveSingleItem().Value.ShouldBe(
            "Potential match based on skill grouping: 1 member holds a related skill. "
            + "Confirm the alias group “.NET” to match them.");
    }

    [Fact]
    public void The_count_and_word_agree_for_several_members()
    {
        IReadOnlyList<MemberAvailability> members =
        [
            new(_priya, [new SkillLevel("C#", 5)], 40m, 0m),
            new(_rahul, [new SkillLevel("ASP.NET CORE", 5)], 40m, 0m),
        ];

        IReadOnlyDictionary<string, string> hints = SkillGroupingHintBuilder.Hints(
            Content(members: members), [Suggested(".NET", "C#", "ASP.NET Core")]);

        hints.ShouldHaveSingleItem().Value.ShouldContain("2 members hold");
    }

    [Fact]
    public void No_group_is_no_hint()
    {
        SkillGroupingHintBuilder.Hints(Content(), []).ShouldBeEmpty();
    }

    [Fact]
    public void A_confirmed_group_is_matching_already_and_is_not_pointed_out()
    {
        SkillAliasGroup confirmed = SkillAliasGroup.CreateConfirmed(
            ProjectBuilder.Owner, AliasGroupDefinition.Create(".NET", ["C#"]).Value, ProjectBuilder.Now);

        SkillGroupingHintBuilder.Hints(Content(), [confirmed]).ShouldBeEmpty();
    }

    [Fact]
    public void A_group_the_task_skill_is_not_in_is_not_pointed_out()
    {
        SkillGroupingHintBuilder.Hints(Content(), [Suggested("C#", "F#")]).ShouldBeEmpty();
    }

    [Fact]
    public void A_task_unassigned_for_another_reason_is_not_pointed_out()
    {
        SkillGroupingHintBuilder.Hints(
            Content(UnassignedReason.InsufficientCapacity), [Suggested(".NET", "C#")]).ShouldBeEmpty();
    }
}
