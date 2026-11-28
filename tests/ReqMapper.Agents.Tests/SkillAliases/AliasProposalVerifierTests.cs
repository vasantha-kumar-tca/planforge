using System.Text.Json;
using ReqMapper.Agents.Abstractions.SkillAliases;
using ReqMapper.Agents.Agents.SkillAliasSuggester;
using ReqMapper.Agents.Tests.TestDoubles;

namespace ReqMapper.Agents.Tests.SkillAliases;

public sealed class AliasProposalVerifierTests
{
    private static readonly string[] _team = ["C#", "ASP.NET Core", ".NET", "Python", "Django"];

    private readonly AliasProposalVerifier _verifier = new(new UpperCaseSkillNameNormaliser());

    private AliasSuggestions Verify(params AliasProposalGroup[] groups) => _verifier.Verify(new AliasProposal(groups), _team);

    private static AliasProposalGroup Group(string canonical, params string[] aliases) => new(canonical, aliases);

    [Fact]
    public void A_group_of_requested_names_is_kept_as_proposed()
    {
        AliasSuggestions result = Verify(Group(".NET", "C#", "ASP.NET Core"));

        result.Outcome.ShouldBe(AliasSuggestionOutcome.Completed);
        result.DiscardedGroupCount.ShouldBe(0);
        ProposedAliasGroup group = result.Groups.ShouldHaveSingleItem();
        group.CanonicalName.ShouldBe(".NET");
        group.AliasNames.ShouldBe(["C#", "ASP.NET Core"]);
    }

    [Fact]
    public void An_empty_proposal_gives_a_completed_result_with_no_groups()
    {
        AliasSuggestions result = Verify();

        result.Outcome.ShouldBe(AliasSuggestionOutcome.Completed);
        result.Groups.ShouldBeEmpty();
        result.DiscardedGroupCount.ShouldBe(0);
    }

    [Fact]
    public void The_canonical_name_may_be_a_name_nobody_typed()
    {
        AliasSuggestions result = Verify(Group("Microsoft stack", "C#", "ASP.NET Core"));

        ProposedAliasGroup group = result.Groups.ShouldHaveSingleItem();
        group.CanonicalName.ShouldBe("Microsoft stack");
        group.AliasNames.ShouldBe(["C#", "ASP.NET Core"]);
    }

    [Fact]
    public void An_alias_the_team_never_typed_is_dropped_and_the_rest_of_the_group_stays()
    {
        AliasSuggestions result = Verify(Group(".NET", "C#", "F#", "ASP.NET Core"));

        result.Groups.ShouldHaveSingleItem().AliasNames.ShouldBe(["C#", "ASP.NET Core"]);
        result.DiscardedGroupCount.ShouldBe(0);
    }

    [Fact]
    public void An_alias_matches_a_requested_name_through_the_host_normaliser_and_returns_the_requested_spelling()
    {
        AliasSuggestions result = Verify(Group(" .net ", " c# "));

        ProposedAliasGroup group = result.Groups.ShouldHaveSingleItem();
        group.CanonicalName.ShouldBe(".NET");
        group.AliasNames.ShouldBe(["C#"]);
    }

    [Fact]
    public void Repeated_aliases_are_listed_once()
    {
        AliasSuggestions result = Verify(Group(".NET", "C#", "c#", " C# "));

        result.Groups.ShouldHaveSingleItem().AliasNames.ShouldBe(["C#"]);
    }

    [Fact]
    public void An_alias_equal_to_the_canonical_name_is_removed()
    {
        AliasSuggestions result = Verify(Group(".NET", ".net", "C#"));

        result.Groups.ShouldHaveSingleItem().AliasNames.ShouldBe(["C#"]);
    }

    [Fact]
    public void A_group_whose_aliases_were_all_invented_is_dropped_and_counted()
    {
        AliasSuggestions result = Verify(Group("Rust", "Cargo", "Tokio"));

        result.Groups.ShouldBeEmpty();
        result.DiscardedGroupCount.ShouldBe(1);
    }

    [Fact]
    public void A_group_that_links_only_one_requested_name_is_dropped_even_when_the_canonical_name_is_new()
    {
        AliasSuggestions result = Verify(Group("Microsoft stack", "C#"));

        result.Groups.ShouldBeEmpty();
        result.DiscardedGroupCount.ShouldBe(1);
    }

    [Fact]
    public void A_group_with_a_requested_canonical_name_and_no_valid_alias_is_dropped()
    {
        AliasSuggestions result = Verify(Group("C#", "F#"));

        result.Groups.ShouldBeEmpty();
        result.DiscardedGroupCount.ShouldBe(1);
    }

    [Fact]
    public void A_group_with_a_requested_canonical_name_and_one_valid_alias_links_two_names_and_is_kept()
    {
        AliasSuggestions result = Verify(Group("C#", ".NET"));

        result.Groups.ShouldHaveSingleItem().AliasNames.ShouldBe([".NET"]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void A_group_without_a_canonical_name_is_dropped_and_counted(string canonical)
    {
        AliasSuggestions result = Verify(Group(canonical, "C#", ".NET"));

        result.Groups.ShouldBeEmpty();
        result.DiscardedGroupCount.ShouldBe(1);
    }

    [Fact]
    public void A_name_belongs_to_the_first_group_that_claims_it()
    {
        AliasSuggestions result = Verify(
            Group(".NET", "C#", "ASP.NET Core"),
            Group("Web", "ASP.NET Core", "Django", "Python"));

        result.Groups.Count.ShouldBe(2);
        result.Groups[0].AliasNames.ShouldBe(["C#", "ASP.NET Core"]);
        result.Groups[1].AliasNames.ShouldBe(["Django", "Python"]);
        result.DiscardedGroupCount.ShouldBe(0);
    }

    [Fact]
    public void A_later_group_left_with_fewer_than_two_names_after_losing_claimed_ones_is_dropped_and_counted()
    {
        AliasSuggestions result = Verify(
            Group(".NET", "C#", "ASP.NET Core"),
            Group("Microsoft stack", "ASP.NET Core", "Python"));

        result.Groups.ShouldHaveSingleItem().CanonicalName.ShouldBe(".NET");
        result.DiscardedGroupCount.ShouldBe(1);
    }

    [Fact]
    public void A_later_group_whose_canonical_name_is_already_claimed_is_dropped_and_counted()
    {
        AliasSuggestions result = Verify(
            Group(".NET", "C#"),
            Group("c#", "Python", "Django"));

        result.Groups.ShouldHaveSingleItem().CanonicalName.ShouldBe(".NET");
        result.DiscardedGroupCount.ShouldBe(1);
    }

    [Fact]
    public void Two_groups_with_the_same_new_canonical_name_keep_only_the_first()
    {
        AliasSuggestions result = Verify(
            Group("Backend", "C#", ".NET"),
            Group("backend", "Python", "Django"));

        result.Groups.ShouldHaveSingleItem().AliasNames.ShouldBe(["C#", ".NET"]);
        result.DiscardedGroupCount.ShouldBe(1);
    }

    [Fact]
    public void Dropped_groups_are_counted_once_each_and_dropped_aliases_are_not_counted()
    {
        AliasSuggestions result = Verify(
            Group(".NET", "C#", "Invented"),
            Group("Rust", "Cargo", "Tokio"),
            Group("Nothing", "Nope"));

        result.Groups.ShouldHaveSingleItem();
        result.DiscardedGroupCount.ShouldBe(2);
    }

    [Fact]
    public void A_null_group_is_dropped_and_counted()
    {
        AliasProposal proposal = ProposalFrom("""{"groups":[null,{"canonicalName":".NET","aliases":["C#"]}]}""");

        AliasSuggestions result = _verifier.Verify(proposal, _team);

        result.DiscardedGroupCount.ShouldBe(1);
        result.Groups.ShouldHaveSingleItem().CanonicalName.ShouldBe(".NET");
    }

    [Fact]
    public void A_null_alias_is_dropped_and_the_rest_of_the_group_stays()
    {
        AliasProposal proposal = ProposalFrom("""{"groups":[{"canonicalName":".NET","aliases":["C#",null,"ASP.NET Core"]}]}""");

        AliasSuggestions result = _verifier.Verify(proposal, _team);

        result.Groups.ShouldHaveSingleItem().AliasNames.ShouldBe(["C#", "ASP.NET Core"]);
        result.DiscardedGroupCount.ShouldBe(0);
    }

    [Fact]
    public void The_submitted_skill_count_is_the_number_of_requested_names()
    {
        _verifier.Verify(new AliasProposal([]), _team).SubmittedSkillCount.ShouldBe(_team.Length);
    }

    private static AliasProposal ProposalFrom(string json) =>
        JsonSerializer.Deserialize(json, AgentsJsonContext.Default.AliasProposal).ShouldNotBeNull();
}
