using PlanForge.Domain.ResourcePool;
using PlanForge.Domain.Results;
using PlanForge.Domain.SkillAliases;

namespace PlanForge.Domain.Tests.SkillAliases;

public sealed class AliasGroupDefinitionTests
{
    [Fact]
    public void A_valid_definition_keeps_the_typed_names_in_order()
    {
        Result<AliasGroupDefinition> result = AliasGroupDefinition.Create(" .NET ", ["C#", "ASP.NET  Core"]);

        result.IsSuccess.ShouldBeTrue();
        result.Value.CanonicalName.DisplayName.ShouldBe(".NET");
        result.Value.Aliases.Select(alias => alias.DisplayName).ShouldBe(["C#", "ASP.NET Core"]);
        result.Value.AllNames.Select(name => name.DisplayName).ShouldBe([".NET", "C#", "ASP.NET Core"]);
    }

    [Fact]
    public void One_alias_is_accepted()
    {
        AliasGroupDefinition.Create(".NET", ["C#"]).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void The_maximum_number_of_aliases_is_accepted()
    {
        string[] aliases = Enumerable.Range(1, SkillAliasLimits.MaxAliases).Select(number => $"Skill {number}").ToArray();

        AliasGroupDefinition.Create(".NET", aliases).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void One_alias_too_many_is_rejected()
    {
        string[] aliases = Enumerable.Range(1, SkillAliasLimits.MaxAliases + 1).Select(number => $"Skill {number}").ToArray();

        Result<AliasGroupDefinition> result = AliasGroupDefinition.Create(".NET", aliases);

        result.Errors.ShouldHaveSingleItem().ShouldBe(SkillAliasErrors.TooManyAliases);
    }

    [Fact]
    public void No_aliases_is_rejected()
    {
        Result<AliasGroupDefinition> result = AliasGroupDefinition.Create(".NET", []);

        result.Errors.ShouldHaveSingleItem().ShouldBe(SkillAliasErrors.AliasesRequired);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void A_blank_canonical_name_is_rejected_at_the_canonical_name(string canonical)
    {
        Result<AliasGroupDefinition> result = AliasGroupDefinition.Create(canonical, ["C#"]);

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Code.ShouldBe(ResourcePoolErrors.SkillNameRequired.Code);
        error.Target.ShouldBe("CanonicalName");
    }

    [Fact]
    public void A_canonical_name_that_is_too_long_is_rejected_at_the_canonical_name()
    {
        Result<AliasGroupDefinition> result = AliasGroupDefinition.Create(
            new string('a', ResourcePoolLimits.MaxSkillNameLength + 1), ["C#"]);

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Code.ShouldBe(ResourcePoolErrors.SkillNameTooLong.Code);
        error.Target.ShouldBe("CanonicalName");
    }

    [Fact]
    public void A_blank_alias_is_rejected_at_its_position()
    {
        Result<AliasGroupDefinition> result = AliasGroupDefinition.Create(".NET", ["C#", " "]);

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Code.ShouldBe(ResourcePoolErrors.SkillNameRequired.Code);
        error.Target.ShouldBe("Aliases[1]");
    }

    [Fact]
    public void An_alias_that_is_too_long_is_rejected_at_its_position()
    {
        Result<AliasGroupDefinition> result = AliasGroupDefinition.Create(
            ".NET", ["C#", new string('a', ResourcePoolLimits.MaxSkillNameLength + 1)]);

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Code.ShouldBe(ResourcePoolErrors.SkillNameTooLong.Code);
        error.Target.ShouldBe("Aliases[1]");
    }

    [Fact]
    public void An_alias_equal_to_the_canonical_name_is_a_duplicate()
    {
        Result<AliasGroupDefinition> result = AliasGroupDefinition.Create(".NET", ["C#", " .net "]);

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Code.ShouldBe("SkillAliases.DuplicateAlias");
        error.Message.ShouldBe("'.net' is the same skill as '.NET'.");
        error.Target.ShouldBe("Aliases[1]");
    }

    [Fact]
    public void A_repeated_alias_is_a_duplicate_of_the_first_one()
    {
        Result<AliasGroupDefinition> result = AliasGroupDefinition.Create(".NET", ["C#", "ASP.NET", "c#"]);

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Message.ShouldBe("'c#' is the same skill as 'C#'.");
        error.Target.ShouldBe("Aliases[2]");
    }

    [Fact]
    public void Names_that_differ_only_in_symbols_are_not_duplicates()
    {
        AliasGroupDefinition.Create("C", ["C#"]).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void Every_broken_rule_is_reported_at_once()
    {
        Result<AliasGroupDefinition> result = AliasGroupDefinition.Create("", ["C#", "", "c#"]);

        result.Errors.Select(error => error.Target).ShouldBe(["CanonicalName", "Aliases[1]", "Aliases[2]"]);
    }
}
