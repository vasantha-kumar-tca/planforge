using Microsoft.Extensions.DependencyInjection;
using PlanForge.Agents.Abstractions.Matching;
using PlanForge.Agents.Matching;
using static PlanForge.Agents.Tests.TestData.PoolBuilder;

namespace PlanForge.Agents.Tests.Matching;

public sealed class SkillHolderCounterTests
{
    private readonly SkillHolderCounter _counter = new();

    private static ConfirmedAliasGroup[] NoGroups => [];

    private int HolderCount(SkillHolderQuery query, string skill) =>
        _counter.Count(query).Single(count => count.SkillKey == Key(skill)).HolderCount;

    [Fact]
    public void Dot_net_has_one_holder_on_the_seeded_team_before_any_group_is_confirmed()
    {
        SkillHolderQuery query = Query(DemoTeam.All, NoGroups, MinimumProficiency, ".NET");

        HolderCount(query, ".NET").ShouldBe(1);
    }

    [Fact]
    public void Dot_net_has_three_holders_once_csharp_and_aspnet_core_are_grouped_with_it()
    {
        SkillHolderQuery query = Query(DemoTeam.All, [DemoTeam.DotNetFamily], MinimumProficiency, ".NET");

        HolderCount(query, ".NET").ShouldBe(3);
    }

    [Fact]
    public void The_holders_after_grouping_are_Rahul_Tomas_and_Priya()
    {
        var matcher = new SkillMatcher([DemoTeam.DotNetFamily]);

        PoolMemberSkills[] holders = [.. DemoTeam.All.Where(member => matcher.Holds(member, Key(".NET"), MinimumProficiency))];

        holders.ShouldBe([DemoTeam.Rahul, DemoTeam.Tomas, DemoTeam.Priya], ignoreOrder: true);
    }

    [Fact]
    public void Csharp_alone_keeps_three_holders_and_is_not_changed_by_grouping_it_with_dot_net()
    {
        HolderCount(Query(DemoTeam.All, NoGroups, MinimumProficiency, "C#"), "C#").ShouldBe(3);
        HolderCount(Query(DemoTeam.All, [DemoTeam.DotNetFamily], MinimumProficiency, "C#"), "C#").ShouldBe(3);
    }

    [Fact]
    public void Every_key_of_a_group_gets_the_same_group_total()
    {
        SkillHolderQuery query = Query(DemoTeam.All, [DemoTeam.DotNetFamily], MinimumProficiency, ".NET", "C#", "ASP.NET Core");

        _counter.Count(query).Select(count => count.HolderCount).ShouldBe([3, 3, 3]);
    }

    [Fact]
    public void A_minimum_proficiency_excludes_members_who_hold_the_group_only_below_it()
    {
        SkillHolderQuery query = Query(DemoTeam.All, [DemoTeam.DotNetFamily], minimumProficiency: 4, ".NET");

        HolderCount(query, ".NET").ShouldBe(2);
    }

    [Fact]
    public void A_minimum_proficiency_above_every_member_gives_zero_holders()
    {
        SkillHolderQuery query = Query(DemoTeam.All, [DemoTeam.DotNetFamily], minimumProficiency: 6, ".NET");

        HolderCount(query, ".NET").ShouldBe(0);
    }

    [Fact]
    public void A_skill_nobody_holds_is_reported_with_zero_holders()
    {
        SkillHolderQuery query = Query(DemoTeam.All, NoGroups, MinimumProficiency, "Go");

        HolderCount(query, "Go").ShouldBe(0);
    }

    [Fact]
    public void An_empty_pool_gives_zero_holders_for_every_key()
    {
        SkillHolderQuery query = Query([], [DemoTeam.DotNetFamily], MinimumProficiency, ".NET", "Go");

        _counter.Count(query).Select(count => count.HolderCount).ShouldBe([0, 0]);
    }

    [Fact]
    public void No_requested_keys_give_no_counts()
    {
        _counter.Count(Query(DemoTeam.All, NoGroups, MinimumProficiency)).ShouldBeEmpty();
    }

    [Fact]
    public void A_skill_with_a_similar_name_is_not_counted()
    {
        PoolMemberSkills cDeveloper = Member(("C", 5));
        SkillHolderQuery query = Query([cDeveloper], [Group(".NET", "C#")], MinimumProficiency, "C#", ".NET", "C");

        _counter.Count(query).Select(count => count.HolderCount).ShouldBe([0, 0, 1]);
    }

    [Fact]
    public void Counts_follow_the_order_of_the_requested_keys()
    {
        SkillHolderQuery query = Query(DemoTeam.All, NoGroups, MinimumProficiency, "Python", "Angular", "Azure");

        _counter.Count(query).Select(count => count.SkillKey).ShouldBe([Key("Python"), Key("Angular"), Key("Azure")]);
    }

    [Fact]
    public void A_key_requested_twice_is_counted_once()
    {
        SkillHolderQuery query = Query(DemoTeam.All, NoGroups, MinimumProficiency, "C#", "C#");

        _counter.Count(query).Count.ShouldBe(1);
    }

    [Fact]
    public void Counting_twice_on_shuffled_members_and_groups_gives_identical_results()
    {
        ConfirmedAliasGroup jvm = Group("JVM", "Java", "Spring Boot");
        string[] skills = [".NET", "C#", "JVM", "Java", "Python"];
        SkillHolderQuery ordered = Query(DemoTeam.All, [DemoTeam.DotNetFamily, jvm], MinimumProficiency, skills);
        SkillHolderQuery shuffled = Query([.. DemoTeam.All.Reverse()], [jvm, DemoTeam.DotNetFamily], MinimumProficiency, skills);

        _counter.Count(shuffled).ShouldBe(_counter.Count(ordered));
    }

    [Fact]
    public void Two_groups_that_share_a_key_throw_an_argument_exception()
    {
        SkillHolderQuery query = Query(DemoTeam.All, [Group(".NET", "C#"), Group("Microsoft stack", "C#")], MinimumProficiency, ".NET");

        Should.Throw<ArgumentException>(() => _counter.Count(query));
    }

    [Fact]
    public void Overlapping_groups_throw_even_when_no_requested_key_is_in_them()
    {
        SkillHolderQuery query = Query(DemoTeam.All, [Group(".NET", "C#"), Group("Microsoft stack", "C#")], MinimumProficiency, "Python");

        Should.Throw<ArgumentException>(() => _counter.Count(query));
    }

    [Fact]
    public void Registration_provides_the_counter_as_its_abstraction()
    {
        ServiceDescriptor registration = new ServiceCollection().AddPlanForgeAgents().Single(
            descriptor => descriptor.ServiceType == typeof(ISkillHolderCounter));

        registration.ImplementationType.ShouldBe(typeof(SkillHolderCounter));
        registration.Lifetime.ShouldBe(ServiceLifetime.Singleton);
    }
}
