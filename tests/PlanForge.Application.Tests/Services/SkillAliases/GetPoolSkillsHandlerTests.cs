using PlanForge.Agents.Abstractions.Matching;
using PlanForge.Application.Contracts.Repositories.ResourcePool;
using PlanForge.Application.Contracts.Repositories.SkillAliases;
using PlanForge.Application.Models.SkillAliases;
using PlanForge.Application.Services.SkillAliases;
using PlanForge.Application.Tests.TestData;
using PlanForge.Domain.ResourcePool;
using PlanForge.Domain.SkillAliases;

namespace PlanForge.Application.Tests.Services.SkillAliases;

public sealed class GetPoolSkillsHandlerTests
{
    private readonly ITeamMemberRepository _members = Substitute.For<ITeamMemberRepository>();
    private readonly ISkillAliasGroupRepository _groups = Substitute.For<ISkillAliasGroupRepository>();
    private readonly FakeSkillHolderCounter _counter = new();
    private readonly GetPoolSkillsHandler _handler;

    public GetPoolSkillsHandlerTests()
    {
        GivenGroups();
        _handler = new GetPoolSkillsHandler(_members, _groups, _counter);
    }

    [Fact]
    public async Task Without_groups_each_skill_is_a_row_with_its_holder_count_sorted_by_name_ignoring_case()
    {
        GivenMembers(
            MemberBuilder.Valid("Rahul", 40m, new SkillEntry("sql", 4), new SkillEntry("C#", 5)),
            MemberBuilder.Valid("Tomas", 40m, new SkillEntry("Azure", 3), new SkillEntry("SQL", 2)));

        PoolSkillsResponse result = await _handler.HandleAsync(TestContext.Current.CancellationToken);

        Describe(result).ShouldBe(["Azure: 1", "C#: 1", "SQL: 2"]);
        result.Skills.ShouldAllBe(skill => skill.AliasGroupId == null && skill.Aliases.Count == 0);
    }

    [Fact]
    public async Task A_skill_spelled_differently_by_members_shows_the_ordinal_first_spelling()
    {
        GivenMembers(
            MemberBuilder.Valid("Rahul", 40m, new SkillEntry("sql", 4)),
            MemberBuilder.Valid("Tomas", 40m, new SkillEntry("SQL", 4)));

        PoolSkillsResponse result = await _handler.HandleAsync(TestContext.Current.CancellationToken);

        Describe(result).ShouldBe(["SQL: 2"]);
    }

    [Fact]
    public async Task A_confirmed_group_is_one_row_with_its_aliases_and_a_group_total()
    {
        SkillAliasGroup dotNet = GroupBuilder.Confirmed(".NET", "C#", "ASP.NET Core");
        GivenGroups(dotNet);
        GivenMembers(
            MemberBuilder.Valid("Rahul", 40m, new SkillEntry("C#", 5)),
            MemberBuilder.Valid("Tomas", 40m, new SkillEntry("ASP.NET Core", 3)),
            MemberBuilder.Valid("Priya", 40m, new SkillEntry(".NET", 4), new SkillEntry("SQL", 4)));

        PoolSkillsResponse result = await _handler.HandleAsync(TestContext.Current.CancellationToken);

        Describe(result).ShouldBe([".NET: 3", "SQL: 1"]);
        PoolSkill row = result.Skills[0];
        row.AliasGroupId.ShouldBe(dotNet.Id.Value);
        row.Aliases.ShouldBe(["C#", "ASP.NET Core"]);
    }

    [Fact]
    public async Task A_confirmed_group_nobody_holds_still_shows_with_a_zero_count()
    {
        GivenGroups(GroupBuilder.Confirmed(".NET", "C#"));
        GivenMembers(MemberBuilder.Valid("Rahul", 40m, new SkillEntry("SQL", 4)));

        PoolSkillsResponse result = await _handler.HandleAsync(TestContext.Current.CancellationToken);

        Describe(result).ShouldBe([".NET: 0", "SQL: 1"]);
    }

    [Fact]
    public async Task Suggested_and_rejected_groups_change_no_rows_and_no_counts()
    {
        GivenMembers(
            MemberBuilder.Valid("Rahul", 40m, new SkillEntry("C#", 5)),
            MemberBuilder.Valid("Priya", 40m, new SkillEntry(".NET", 4)));
        GivenGroups(GroupBuilder.Suggested(".NET", "C#"), GroupBuilder.Rejected("Dot net", ".NET"));

        PoolSkillsResponse result = await _handler.HandleAsync(TestContext.Current.CancellationToken);

        Describe(result).ShouldBe([".NET: 1", "C#: 1"]);
        _counter.LastQuery.ShouldNotBeNull().ConfirmedGroups.ShouldBeEmpty();
    }

    [Fact]
    public async Task Holders_are_counted_from_the_lowest_proficiency_up()
    {
        GivenMembers(MemberBuilder.Valid("Rahul", 40m, new SkillEntry("C#", Proficiency.Minimum)));

        PoolSkillsResponse result = await _handler.HandleAsync(TestContext.Current.CancellationToken);

        _counter.LastQuery.ShouldNotBeNull().MinimumProficiency.ShouldBe(Proficiency.Minimum);
        Describe(result).ShouldBe(["C#: 1"]);
    }

    [Fact]
    public async Task The_counter_gets_the_confirmed_group_with_its_canonical_key_among_all_keys()
    {
        GivenGroups(GroupBuilder.Confirmed(".NET", "c#"));
        GivenMembers(MemberBuilder.Valid("Rahul", 40m, new SkillEntry("C#", 5)));

        await _handler.HandleAsync(TestContext.Current.CancellationToken);

        SkillHolderQuery query = _counter.LastQuery.ShouldNotBeNull();
        ConfirmedAliasGroup group = query.ConfirmedGroups.ShouldHaveSingleItem();
        group.CanonicalKey.ShouldBe(".NET");
        group.SkillKeys.ShouldBe([".NET", "C#"], ignoreOrder: true);
        query.SkillKeys.ShouldBe([".NET"]);
    }

    [Fact]
    public async Task Rows_and_their_order_do_not_depend_on_the_order_of_members_or_groups()
    {
        SkillAliasGroup dotNet = GroupBuilder.Confirmed(".NET", "C#");
        SkillAliasGroup cloud = GroupBuilder.Confirmed("Cloud", "Azure");
        TeamMember[] members =
        [
            MemberBuilder.Valid("Rahul", 40m, new SkillEntry("C#", 5), new SkillEntry("Azure", 2)),
            MemberBuilder.Valid("Tomas", 40m, new SkillEntry("sql", 4), new SkillEntry("Go", 3)),
            MemberBuilder.Valid("Priya", 40m, new SkillEntry("SQL", 4)),
        ];
        GivenGroups(dotNet, cloud);
        GivenMembers(members);
        PoolSkillsResponse first = await _handler.HandleAsync(TestContext.Current.CancellationToken);

        GivenGroups(cloud, dotNet);
        GivenMembers([.. members.Reverse()]);
        PoolSkillsResponse second = await _handler.HandleAsync(TestContext.Current.CancellationToken);

        Describe(first).ShouldBe([".NET: 1", "Cloud: 1", "Go: 1", "SQL: 2"]);
        Describe(second).ShouldBe(Describe(first));
    }

    private static string[] Describe(PoolSkillsResponse response) =>
        [.. response.Skills.Select(skill => $"{skill.Name}: {skill.HolderCount}")];

    private void GivenMembers(params TeamMember[] members) =>
        _members.ListAsync(Arg.Any<CancellationToken>()).Returns(members);

    private void GivenGroups(params SkillAliasGroup[] groups) =>
        _groups.ListAsync(Arg.Any<CancellationToken>()).Returns(groups);
}
