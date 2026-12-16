using PlanForge.Agents.Abstractions.Matching;
using PlanForge.Agents.Matching;
using static PlanForge.Agents.Tests.TestData.PoolBuilder;

namespace PlanForge.Agents.Tests.Matching;

public sealed class SkillMatcherTests
{
    private static SkillMatcher MatcherWith(params ConfirmedAliasGroup[] groups) => new(groups);

    [Fact]
    public void A_skill_in_no_group_matches_only_itself()
    {
        SkillMatcher matcher = MatcherWith(Group(".NET", "C#"));
        PoolMemberSkills member = Member(("Java", 4));

        matcher.Holds(member, Key("Java"), MinimumProficiency).ShouldBeTrue();
        matcher.Holds(member, Key("Kotlin"), MinimumProficiency).ShouldBeFalse();
    }

    [Fact]
    public void Without_any_group_a_member_holds_only_the_skills_they_list()
    {
        SkillMatcher matcher = MatcherWith();

        matcher.Holds(Member(("C#", 4)), Key(".NET"), MinimumProficiency).ShouldBeFalse();
    }

    [Fact]
    public void A_holder_of_an_alias_qualifies_for_the_canonical_skill()
    {
        SkillMatcher matcher = MatcherWith(Group(".NET", "C#", "ASP.NET Core"));

        matcher.Holds(Member(("C#", 4)), Key(".NET"), MinimumProficiency).ShouldBeTrue();
    }

    [Fact]
    public void A_holder_of_the_canonical_skill_qualifies_for_an_alias()
    {
        SkillMatcher matcher = MatcherWith(Group(".NET", "C#", "ASP.NET Core"));

        matcher.Holds(Member((".NET", 4)), Key("C#"), MinimumProficiency).ShouldBeTrue();
    }

    [Fact]
    public void A_holder_of_one_alias_qualifies_for_another_alias_of_the_same_group()
    {
        SkillMatcher matcher = MatcherWith(Group(".NET", "C#", "ASP.NET Core"));

        matcher.Holds(Member(("ASP.NET Core", 4)), Key("C#"), MinimumProficiency).ShouldBeTrue();
    }

    [Fact]
    public void An_alias_at_the_minimum_proficiency_qualifies_for_the_canonical_skill()
    {
        SkillMatcher matcher = MatcherWith(Group(".NET", "C#"));

        matcher.Holds(Member(("C#", 3)), Key(".NET"), minimumProficiency: 3).ShouldBeTrue();
    }

    [Fact]
    public void An_alias_one_level_below_the_minimum_proficiency_does_not_qualify_for_the_canonical_skill()
    {
        SkillMatcher matcher = MatcherWith(Group(".NET", "C#"));

        matcher.Holds(Member(("C#", 2)), Key(".NET"), minimumProficiency: 3).ShouldBeFalse();
    }

    [Fact]
    public void The_highest_proficiency_among_the_group_keys_decides()
    {
        SkillMatcher matcher = MatcherWith(Group(".NET", "C#", "ASP.NET Core"));
        PoolMemberSkills member = Member((".NET", 1), ("C#", 2), ("ASP.NET Core", 4));

        matcher.Holds(member, Key(".NET"), minimumProficiency: 4).ShouldBeTrue();
    }

    [Fact]
    public void Low_proficiencies_spread_over_several_keys_do_not_add_up()
    {
        SkillMatcher matcher = MatcherWith(Group(".NET", "C#", "ASP.NET Core"));
        PoolMemberSkills member = Member((".NET", 2), ("C#", 2), ("ASP.NET Core", 2));

        matcher.Holds(member, Key(".NET"), minimumProficiency: 3).ShouldBeFalse();
    }

    [Fact]
    public void A_skill_with_a_similar_name_in_no_group_is_a_different_skill()
    {
        SkillMatcher matcher = MatcherWith(Group(".NET", "C#"));

        matcher.Holds(Member(("C", 5)), Key(".NET"), MinimumProficiency).ShouldBeFalse();
        matcher.Holds(Member(("C", 5)), Key("C#"), MinimumProficiency).ShouldBeFalse();
    }

    [Fact]
    public void A_member_with_no_skills_holds_nothing()
    {
        SkillMatcher matcher = MatcherWith(Group(".NET", "C#"));

        matcher.Holds(Member(), Key(".NET"), MinimumProficiency).ShouldBeFalse();
    }

    [Fact]
    public void A_group_matches_only_its_own_keys_not_those_of_another_group()
    {
        SkillMatcher matcher = MatcherWith(Group(".NET", "C#"), Group("JVM", "Java"));

        matcher.Holds(Member(("Java", 5)), Key(".NET"), MinimumProficiency).ShouldBeFalse();
        matcher.Holds(Member(("Java", 5)), Key("JVM"), MinimumProficiency).ShouldBeTrue();
    }

    [Fact]
    public void A_group_whose_key_list_omits_the_canonical_key_still_includes_it()
    {
        SkillMatcher matcher = MatcherWith(new ConfirmedAliasGroup(Key(".NET"), [Key("C#")]));

        matcher.Holds(Member((".NET", 4)), Key("C#"), MinimumProficiency).ShouldBeTrue();
    }

    [Fact]
    public void Two_groups_that_share_a_key_are_a_host_bug_and_throw()
    {
        Should.Throw<ArgumentException>(() => MatcherWith(Group(".NET", "C#"), Group("Microsoft stack", "C#")));
    }

    [Fact]
    public void A_canonical_key_that_is_an_alias_of_another_group_throws()
    {
        Should.Throw<ArgumentException>(() => MatcherWith(Group(".NET", "C#"), Group("C#", "C Sharp")));
    }

    [Fact]
    public void The_same_group_passed_twice_overlaps_itself_and_throws()
    {
        Should.Throw<ArgumentException>(() => MatcherWith(Group(".NET", "C#"), Group(".NET", "C#")));
    }

    [Fact]
    public void A_key_repeated_inside_one_group_is_tolerated()
    {
        Should.NotThrow(() => MatcherWith(new ConfirmedAliasGroup(Key(".NET"), [Key(".NET"), Key("C#"), Key("C#")])));
    }

    [Fact]
    public void Count_holders_counts_each_member_once_even_when_they_hold_several_keys_of_the_group()
    {
        SkillMatcher matcher = MatcherWith(DemoTeam.DotNetFamily);

        matcher.CountHolders([Member((".NET", 4), ("C#", 4), ("ASP.NET Core", 4))], Key(".NET"), MinimumProficiency).ShouldBe(1);
    }

    [Fact]
    public void The_group_key_of_an_alias_is_the_canonical_key_and_of_an_ungrouped_skill_itself()
    {
        SkillMatcher matcher = MatcherWith(Group(".NET", "C#"));

        matcher.GroupKey(Key("C#")).ShouldBe(matcher.GroupKey(Key(".NET")));
        matcher.GroupKey(Key("Java")).ShouldBe(Key("Java"));
    }

    [Fact]
    public void Held_proficiency_is_the_best_across_the_alias_group()
    {
        SkillMatcher matcher = MatcherWith(Group(".NET", "C#"));

        matcher.HeldProficiency(Member(("C#", 2), (".NET", 4)), Key("C#")).ShouldBe(4);
    }

    [Fact]
    public void Held_proficiency_is_zero_when_the_member_holds_nothing_of_the_group()
    {
        SkillMatcher matcher = MatcherWith(Group(".NET", "C#"));

        matcher.HeldProficiency(Member(("Java", 5)), Key("C#")).ShouldBe(0);
    }

    [Fact]
    public void Held_years_are_those_of_the_entry_at_the_best_proficiency()
    {
        SkillMatcher matcher = MatcherWith(Group(".NET", "C#"));
        PoolMemberSkills member = new([new SkillLevel(Key("C#"), 2, 9), new SkillLevel(Key(".NET"), 4, 3)]);

        matcher.HeldYears(member, Key("C#")).ShouldBe(3);
    }

    [Fact]
    public void Held_years_take_the_largest_value_when_entries_tie_on_proficiency()
    {
        SkillMatcher matcher = MatcherWith(Group(".NET", "C#"));
        PoolMemberSkills member = new([new SkillLevel(Key("C#"), 4, 2), new SkillLevel(Key(".NET"), 4, 6), new SkillLevel(Key("ASP.NET Core"), 4)]);

        matcher.HeldYears(member, Key(".NET")).ShouldBe(6);
    }

    [Fact]
    public void Held_years_are_null_when_unrecorded_or_the_skill_is_not_held()
    {
        SkillMatcher matcher = MatcherWith();

        matcher.HeldYears(Member(("C#", 4)), Key("C#")).ShouldBeNull();
        matcher.HeldYears(Member(("C#", 4)), Key("Java")).ShouldBeNull();
    }
}
