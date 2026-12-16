using PlanForge.Domain.Results;
using PlanForge.Domain.SkillAliases;
using PlanForge.Domain.Tests.TestData;

namespace PlanForge.Domain.Tests.SkillAliases;

public sealed class SkillAliasGroupTests
{
    private static readonly DateTimeOffset _later = AliasGroupBuilder.Now.AddHours(1);

    [Fact]
    public void A_suggested_group_carries_owner_names_and_time()
    {
        AliasGroupDefinition definition = AliasGroupBuilder.Definition(".NET", "C#", "ASP.NET Core");

        SkillAliasGroup group = SkillAliasGroup.Suggest(AliasGroupBuilder.Owner, definition, AliasGroupBuilder.Now);

        group.Id.Value.ShouldNotBe(Guid.Empty);
        group.OwnerId.ShouldBe(AliasGroupBuilder.Owner);
        group.Status.ShouldBe(SkillAliasGroupStatus.Suggested);
        group.CanonicalName.DisplayName.ShouldBe(".NET");
        group.Aliases.Select(alias => alias.DisplayName).ShouldBe(["C#", "ASP.NET Core"]);
        group.CreatedAt.ShouldBe(AliasGroupBuilder.Now);
        group.UpdatedAt.ShouldBe(AliasGroupBuilder.Now);
    }

    [Fact]
    public void A_group_made_by_hand_is_confirmed_from_the_start()
    {
        SkillAliasGroup group = AliasGroupBuilder.Confirmed();

        group.Status.ShouldBe(SkillAliasGroupStatus.Confirmed);
        group.OwnerId.ShouldBe(AliasGroupBuilder.Owner);
    }

    [Fact]
    public void Two_groups_get_different_ids()
    {
        AliasGroupBuilder.Suggested().Id.ShouldNotBe(AliasGroupBuilder.Suggested().Id);
    }

    [Fact]
    public void A_group_without_an_owner_is_a_programmer_error()
    {
        AliasGroupDefinition definition = AliasGroupBuilder.Definition();

        Should.Throw<ArgumentException>(() => SkillAliasGroup.Suggest(default, definition, AliasGroupBuilder.Now));
        Should.Throw<ArgumentException>(() => SkillAliasGroup.CreateConfirmed(default, definition, AliasGroupBuilder.Now));
    }

    [Fact]
    public void All_names_start_with_the_canonical_name()
    {
        SkillAliasGroup group = AliasGroupBuilder.Confirmed(".NET", "C#", "F#");

        group.AllNames.Select(name => name.DisplayName).ShouldBe([".NET", "C#", "F#"]);
    }

    [Theory]
    [InlineData(SkillAliasGroupStatus.Suggested)]
    [InlineData(SkillAliasGroupStatus.Confirmed)]
    public void Edit_replaces_the_names_and_keeps_the_status(SkillAliasGroupStatus status)
    {
        SkillAliasGroup group = status == SkillAliasGroupStatus.Suggested
            ? AliasGroupBuilder.Suggested(".NET", "C#")
            : AliasGroupBuilder.Confirmed(".NET", "C#");
        SkillAliasGroupId id = group.Id;

        Result result = group.Edit(AliasGroupBuilder.Definition("dotnet", "F#", "VB.NET"), _later);

        result.IsSuccess.ShouldBeTrue();
        group.Id.ShouldBe(id);
        group.Status.ShouldBe(status);
        group.CanonicalName.DisplayName.ShouldBe("dotnet");
        group.Aliases.Select(alias => alias.DisplayName).ShouldBe(["F#", "VB.NET"]);
        group.CreatedAt.ShouldBe(AliasGroupBuilder.Now);
        group.UpdatedAt.ShouldBe(_later);
    }

    [Fact]
    public void A_rejected_group_cannot_be_edited()
    {
        SkillAliasGroup group = AliasGroupBuilder.Rejected(".NET", "C#");

        Result result = group.Edit(AliasGroupBuilder.Definition("dotnet", "F#"), _later);

        result.Errors.ShouldHaveSingleItem().ShouldBe(SkillAliasErrors.RejectedGroupNotEditable);
        group.CanonicalName.DisplayName.ShouldBe(".NET");
        group.Aliases.Select(alias => alias.DisplayName).ShouldBe(["C#"]);
    }

    [Fact]
    public void Edit_then_confirm_keeps_the_edited_names()
    {
        SkillAliasGroup group = AliasGroupBuilder.Suggested(".NET", "C#");

        group.Edit(AliasGroupBuilder.Definition("dotnet", "F#"), _later);
        Result result = group.Confirm(_later);

        result.IsSuccess.ShouldBeTrue();
        group.Status.ShouldBe(SkillAliasGroupStatus.Confirmed);
        group.CanonicalName.DisplayName.ShouldBe("dotnet");
        group.Aliases.Select(alias => alias.DisplayName).ShouldBe(["F#"]);
    }

    [Fact]
    public void Confirm_moves_a_suggestion_to_confirmed()
    {
        SkillAliasGroup group = AliasGroupBuilder.Suggested();

        Result result = group.Confirm(_later);

        result.IsSuccess.ShouldBeTrue();
        group.Status.ShouldBe(SkillAliasGroupStatus.Confirmed);
        group.UpdatedAt.ShouldBe(_later);
    }

    [Fact]
    public void Reject_moves_a_suggestion_to_rejected()
    {
        SkillAliasGroup group = AliasGroupBuilder.Suggested();

        Result result = group.Reject(_later);

        result.IsSuccess.ShouldBeTrue();
        group.Status.ShouldBe(SkillAliasGroupStatus.Rejected);
        group.UpdatedAt.ShouldBe(_later);
    }

    [Theory]
    [InlineData(SkillAliasGroupStatus.Confirmed)]
    [InlineData(SkillAliasGroupStatus.Rejected)]
    public void Confirm_needs_a_suggestion(SkillAliasGroupStatus status)
    {
        SkillAliasGroup group = GroupWithStatus(status);

        Result result = group.Confirm(_later);

        result.Errors.ShouldHaveSingleItem().ShouldBe(SkillAliasErrors.NotSuggested);
        group.Status.ShouldBe(status);
        group.UpdatedAt.ShouldBe(AliasGroupBuilder.Now);
    }

    [Theory]
    [InlineData(SkillAliasGroupStatus.Confirmed)]
    [InlineData(SkillAliasGroupStatus.Rejected)]
    public void Reject_needs_a_suggestion(SkillAliasGroupStatus status)
    {
        SkillAliasGroup group = GroupWithStatus(status);

        Result result = group.Reject(_later);

        result.Errors.ShouldHaveSingleItem().ShouldBe(SkillAliasErrors.NotSuggested);
        group.Status.ShouldBe(status);
        group.UpdatedAt.ShouldBe(AliasGroupBuilder.Now);
    }

    private static SkillAliasGroup GroupWithStatus(SkillAliasGroupStatus status) => status switch
    {
        SkillAliasGroupStatus.Suggested => AliasGroupBuilder.Suggested(),
        SkillAliasGroupStatus.Confirmed => AliasGroupBuilder.Confirmed(),
        SkillAliasGroupStatus.Rejected => AliasGroupBuilder.Rejected(),
        _ => throw new ArgumentOutOfRangeException(nameof(status)),
    };
}
