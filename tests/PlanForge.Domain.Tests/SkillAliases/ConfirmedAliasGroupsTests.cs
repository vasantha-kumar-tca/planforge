using PlanForge.Domain.Results;
using PlanForge.Domain.SkillAliases;
using PlanForge.Domain.Tests.TestData;

namespace PlanForge.Domain.Tests.SkillAliases;

public sealed class ConfirmedAliasGroupsTests
{
    [Fact]
    public void A_group_with_no_shared_skill_does_not_overlap()
    {
        var confirmed = new ConfirmedAliasGroups([AliasGroupBuilder.Confirmed(".NET", "C#")]);
        SkillAliasGroup candidate = AliasGroupBuilder.Confirmed("Java", "Kotlin");

        confirmed.EnsureNoOverlap(candidate).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void A_shared_alias_is_a_conflict_with_the_exact_message()
    {
        var confirmed = new ConfirmedAliasGroups([AliasGroupBuilder.Confirmed(".NET", "C#")]);
        SkillAliasGroup candidate = AliasGroupBuilder.Suggested("Java", "c#");

        Result result = confirmed.EnsureNoOverlap(candidate);

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Code.ShouldBe("SkillAliases.SkillAlreadyInConfirmedGroup");
        error.Type.ShouldBe(ErrorType.Conflict);
        error.Message.ShouldBe("'c#' is already in the confirmed group '.NET'.");
    }

    [Fact]
    public void A_candidate_canonical_name_that_is_in_a_confirmed_group_is_a_conflict()
    {
        var confirmed = new ConfirmedAliasGroups([AliasGroupBuilder.Confirmed(".NET", "C#")]);
        SkillAliasGroup candidate = AliasGroupBuilder.Suggested("C#", "CSharp");

        Result result = confirmed.EnsureNoOverlap(candidate);

        result.Errors.ShouldHaveSingleItem().Message.ShouldBe("'C#' is already in the confirmed group '.NET'.");
    }

    [Fact]
    public void A_candidate_that_uses_a_confirmed_canonical_name_is_a_conflict()
    {
        var confirmed = new ConfirmedAliasGroups([AliasGroupBuilder.Confirmed(".NET", "C#")]);
        SkillAliasGroup candidate = AliasGroupBuilder.Suggested("dotnet", ".net");

        Result result = confirmed.EnsureNoOverlap(candidate);

        result.Errors.ShouldHaveSingleItem().Message.ShouldBe("'.net' is already in the confirmed group '.NET'.");
    }

    [Fact]
    public void The_first_clashing_name_is_reported()
    {
        var confirmed = new ConfirmedAliasGroups(
        [
            AliasGroupBuilder.Confirmed(".NET", "C#"),
            AliasGroupBuilder.Confirmed("Cloud", "Azure"),
        ]);
        SkillAliasGroup candidate = AliasGroupBuilder.Suggested("Hosting", "Azure", "C#");

        Result result = confirmed.EnsureNoOverlap(candidate);

        result.Errors.ShouldHaveSingleItem().Message.ShouldBe("'Azure' is already in the confirmed group 'Cloud'.");
    }

    [Fact]
    public void The_candidate_does_not_overlap_with_itself()
    {
        SkillAliasGroup group = AliasGroupBuilder.Confirmed(".NET", "C#");
        var confirmed = new ConfirmedAliasGroups([group]);

        confirmed.EnsureNoOverlap(group).IsSuccess.ShouldBeTrue();
    }

    [Theory]
    [InlineData(SkillAliasGroupStatus.Suggested)]
    [InlineData(SkillAliasGroupStatus.Rejected)]
    public void Groups_that_are_not_confirmed_are_ignored(SkillAliasGroupStatus status)
    {
        SkillAliasGroup other = status == SkillAliasGroupStatus.Suggested
            ? AliasGroupBuilder.Suggested(".NET", "C#")
            : AliasGroupBuilder.Rejected(".NET", "C#");
        var confirmed = new ConfirmedAliasGroups([other]);

        confirmed.EnsureNoOverlap(AliasGroupBuilder.Confirmed("CSharp", "C#")).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void No_confirmed_groups_means_no_overlap()
    {
        var confirmed = new ConfirmedAliasGroups([]);

        confirmed.EnsureNoOverlap(AliasGroupBuilder.Confirmed()).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void An_edit_may_keep_its_own_names_and_add_new_ones()
    {
        SkillAliasGroup group = AliasGroupBuilder.Confirmed(".NET", "C#");
        var confirmed = new ConfirmedAliasGroups([group, AliasGroupBuilder.Confirmed("Cloud", "Azure")]);

        Result result = confirmed.EnsureNoOverlap(group.Id, AliasGroupBuilder.Definition(".NET", "C#", "F#"));

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void An_edit_that_takes_a_name_of_another_confirmed_group_is_a_conflict()
    {
        SkillAliasGroup group = AliasGroupBuilder.Confirmed(".NET", "C#");
        var confirmed = new ConfirmedAliasGroups([group, AliasGroupBuilder.Confirmed("Cloud", "Azure")]);

        Result result = confirmed.EnsureNoOverlap(group.Id, AliasGroupBuilder.Definition(".NET", "C#", "azure"));

        result.Errors.ShouldHaveSingleItem().Message.ShouldBe("'azure' is already in the confirmed group 'Cloud'.");
    }
}
