using PlanForge.Domain.ResourcePool;
using PlanForge.Domain.Results;

namespace PlanForge.Domain.Tests.ResourcePool;

public sealed class SkillNameTests
{
    private static SkillName Name(string text) => SkillName.Create(text).Value;

    [Fact]
    public void Case_and_surrounding_spaces_do_not_make_a_different_skill()
    {
        SkillName typed = Name("C#");
        SkillName sloppy = Name(" c# ");

        sloppy.Key.ShouldBe(typed.Key);
        sloppy.ShouldBe(typed);
        sloppy.GetHashCode().ShouldBe(typed.GetHashCode());
    }

    [Fact]
    public void Runs_of_spaces_collapse_to_one()
    {
        Name("ASP.NET  Core").Key.ShouldBe(Name("asp.net core").Key);
    }

    [Fact]
    public void Tabs_and_non_breaking_spaces_count_as_whitespace()
    {
        SkillName name = Name("ASP.NET\t  Core");

        name.DisplayName.ShouldBe("ASP.NET Core");
        name.Key.ShouldBe("ASP.NET CORE");
    }

    [Fact]
    public void Composed_and_decomposed_accents_are_the_same_skill()
    {
        SkillName composed = Name("café");
        SkillName decomposed = Name("café");

        decomposed.Key.ShouldBe(composed.Key);
    }

    [Theory]
    [InlineData("C#", "C")]
    [InlineData(".NET", "NET")]
    [InlineData("Java", "JavaScript")]
    public void Names_that_differ_in_symbols_or_letters_are_different_skills(string first, string second)
    {
        Name(first).Key.ShouldNotBe(Name(second).Key);
        Name(first).ShouldNotBe(Name(second));
    }

    [Fact]
    public void The_display_name_keeps_the_typed_casing()
    {
        SkillName name = Name("  Node.js ");

        name.DisplayName.ShouldBe("Node.js");
        name.Key.ShouldBe("NODE.JS");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t ")]
    public void A_missing_or_blank_name_is_rejected(string? text)
    {
        Result<SkillName> result = SkillName.Create(text ?? string.Empty);

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.ShouldBe(ResourcePoolErrors.SkillNameRequired);
        error.Target.ShouldBe("Name");
    }

    [Theory]
    [InlineData(" c# ", "C#")]
    [InlineData("ASP.NET\t  Core", "ASP.NET CORE")]
    [InlineData("", "")]
    public void ToKey_applies_the_normalisation_rule_to_any_text(string text, string expected)
    {
        SkillName.ToKey(text).ShouldBe(expected);
    }

    [Fact]
    public void ToKey_keeps_symbols_so_C_sharp_is_not_C()
    {
        SkillName.ToKey("C#").ShouldNotBe(SkillName.ToKey("C"));
    }

    [Theory]
    [InlineData("  Node.js ")]
    [InlineData("café")]
    public void The_key_of_a_created_name_is_what_ToKey_returns(string text)
    {
        Name(text).Key.ShouldBe(SkillName.ToKey(text));
    }

    [Fact]
    public void A_name_of_the_maximum_length_is_accepted()
    {
        SkillName.Create(new string('a', ResourcePoolLimits.MaxSkillNameLength)).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void A_name_one_character_too_long_is_rejected()
    {
        Result<SkillName> result = SkillName.Create(new string('a', ResourcePoolLimits.MaxSkillNameLength + 1));

        result.Errors.ShouldHaveSingleItem().ShouldBe(ResourcePoolErrors.SkillNameTooLong);
    }

    [Fact]
    public void The_length_limit_applies_after_whitespace_is_collapsed()
    {
        string padded = "  " + new string('a', ResourcePoolLimits.MaxSkillNameLength) + "   ";

        SkillName.Create(padded).IsSuccess.ShouldBeTrue();
    }
}
