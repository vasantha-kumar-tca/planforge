using PlanForge.Domain.ResourcePool;
using PlanForge.Domain.Results;

namespace PlanForge.Domain.Tests.ResourcePool;

public sealed class TeamNameTests
{
    [Fact]
    public void The_name_is_trimmed_and_its_whitespace_collapsed()
    {
        Result<TeamName> result = TeamName.Create("  Payments   Core ");

        result.IsSuccess.ShouldBeTrue();
        result.Value.DisplayName.ShouldBe("Payments Core");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_blank_name_is_rejected(string? name)
    {
        Result<TeamName> result = TeamName.Create(name);

        result.Errors.ShouldHaveSingleItem().ShouldBe(ResourcePoolErrors.TeamNameRequired);
    }

    [Fact]
    public void A_name_of_the_longest_allowed_length_is_accepted()
    {
        TeamName.Create(new string('a', ResourcePoolLimits.MaxTeamNameLength)).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void A_name_one_character_too_long_is_rejected()
    {
        Result<TeamName> result = TeamName.Create(new string('a', ResourcePoolLimits.MaxTeamNameLength + 1));

        result.Errors.ShouldHaveSingleItem().ShouldBe(ResourcePoolErrors.TeamNameTooLong);
        ResourcePoolErrors.TeamNameTooLong.Target.ShouldBe("Name");
    }

    [Fact]
    public void A_name_whose_key_is_longer_than_the_name_limit_is_too_long()
    {
        // U+0344 normalises (NFC) to two characters, so the key doubles in length while the typed name stays within the limit.
        string name = new('\u0344', ResourcePoolLimits.MaxTeamNameLength);

        Result<TeamName> result = TeamName.Create(name);

        result.Errors.ShouldHaveSingleItem().ShouldBe(ResourcePoolErrors.TeamNameTooLong);
    }

    [Fact]
    public void A_name_at_the_limit_has_a_key_within_the_limit()
    {
        TeamName name = TeamName.Create(new string('a', ResourcePoolLimits.MaxTeamNameLength)).Value;

        name.Key.Length.ShouldBe(ResourcePoolLimits.MaxTeamNameLength);
    }

    [Fact]
    public void Names_that_differ_only_in_case_or_spacing_are_equal()
    {
        TeamName first = TeamName.Create("Payments").Value;
        TeamName second = TeamName.Create("  PAYMENTS ").Value;

        second.Key.ShouldBe(first.Key);
        second.ShouldBe(first);
        second.GetHashCode().ShouldBe(first.GetHashCode());
    }

    [Fact]
    public void Different_names_are_not_equal()
    {
        TeamName.Create("Payments").Value.ShouldNotBe(TeamName.Create("Platform").Value);
    }
}
