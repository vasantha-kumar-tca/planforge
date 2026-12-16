using Microsoft.Extensions.Time.Testing;
using PlanForge.Application.Contracts.Repositories.SkillAliases;
using PlanForge.Application.Models.SkillAliases;
using PlanForge.Application.Services.SkillAliases;
using PlanForge.Application.Tests.TestData;
using PlanForge.Domain.Results;
using PlanForge.Domain.SkillAliases;

namespace PlanForge.Application.Tests.Services.SkillAliases;

public sealed class UpdateSkillAliasGroupHandlerTests
{
    private static readonly DateTimeOffset _editedAt = GroupBuilder.CreatedAt.AddDays(1);

    private readonly ISkillAliasGroupRepository _repository = Substitute.For<ISkillAliasGroupRepository>();
    private readonly IConfirmedGroupsChange _change = Substitute.For<IConfirmedGroupsChange>();
    private readonly UpdateSkillAliasGroupHandler _handler;

    public UpdateSkillAliasGroupHandlerTests()
    {
        _repository.BeginConfirmedGroupsChangeAsync(Arg.Any<CancellationToken>()).Returns(_change);
        GivenGroups();
        _handler = new UpdateSkillAliasGroupHandler(_repository, new FakeTimeProvider(_editedAt));
    }

    [Fact]
    public async Task Editing_a_suggested_group_replaces_its_names_keeps_it_suggested_and_saves()
    {
        SkillAliasGroup group = GivenStoredGroup(GroupBuilder.Suggested(".NET", "C#"));

        Result<SkillAliasGroupResponse> result = await Update(group, ".NET", "C#", "F#");

        result.IsSuccess.ShouldBeTrue();
        result.Value.Aliases.ShouldBe(["C#", "F#"]);
        result.Value.Status.ShouldBe("Suggested");
        group.UpdatedAt.ShouldBe(_editedAt);
        await _change.Received(1).CommitAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Editing_a_confirmed_group_replaces_its_names_and_keeps_it_confirmed()
    {
        SkillAliasGroup group = GivenStoredGroup(GroupBuilder.Confirmed(".NET", "C#"));

        Result<SkillAliasGroupResponse> result = await Update(group, "Dotnet", "C#", "ASP.NET Core");

        result.Value.CanonicalName.ShouldBe("Dotnet");
        result.Value.Aliases.ShouldBe(["C#", "ASP.NET Core"]);
        result.Value.Status.ShouldBe("Confirmed");
        await _change.Received(1).CommitAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task A_confirmed_group_may_keep_its_own_names_while_it_is_edited()
    {
        SkillAliasGroup group = GivenStoredGroup(GroupBuilder.Confirmed(".NET", "C#"));
        GivenGroups(group);

        Result<SkillAliasGroupResponse> result = await Update(group, ".NET", "C#", "F#");

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task A_confirmed_group_cannot_take_a_name_from_another_confirmed_group()
    {
        SkillAliasGroup group = GivenStoredGroup(GroupBuilder.Confirmed(".NET", "C#"));
        GivenGroups(group, GroupBuilder.Confirmed("Cloud", "Azure"));

        Result<SkillAliasGroupResponse> result = await Update(group, ".NET", "C#", "azure");

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Code.ShouldBe("SkillAliases.SkillAlreadyInConfirmedGroup");
        error.Type.ShouldBe(ErrorType.Conflict);
        error.Message.ShouldBe("'azure' is already in the confirmed group 'Cloud'.");
        group.Aliases.Select(alias => alias.DisplayName).ShouldBe(["C#"]);
        await _change.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_suggested_group_is_not_checked_for_overlap_until_it_is_confirmed()
    {
        SkillAliasGroup group = GivenStoredGroup(GroupBuilder.Suggested(".NET", "C#"));
        GivenGroups(group, GroupBuilder.Confirmed("Cloud", "Azure"));

        Result<SkillAliasGroupResponse> result = await Update(group, ".NET", "C#", "Azure");

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task A_rejected_group_cannot_be_edited()
    {
        SkillAliasGroup group = GivenStoredGroup(GroupBuilder.Rejected(".NET", "C#"));

        Result<SkillAliasGroupResponse> result = await Update(group, ".NET", "C#", "F#");

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Code.ShouldBe("SkillAliases.RejectedGroupNotEditable");
        error.Type.ShouldBe(ErrorType.Conflict);
        error.Message.ShouldBe("A rejected group cannot be edited.");
        await _change.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Invalid_names_fail_validation_keep_the_group_and_save_nothing()
    {
        SkillAliasGroup group = GivenStoredGroup(GroupBuilder.Suggested(".NET", "C#"));

        Result<SkillAliasGroupResponse> result = await Update(group, ".NET", "C#", "c#");

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Code.ShouldBe("SkillAliases.DuplicateAlias");
        error.Target.ShouldBe("Aliases[1]");
        group.Aliases.Select(alias => alias.DisplayName).ShouldBe(["C#"]);
        await _change.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Editing_an_unknown_group_or_another_owners_group_returns_not_found_with_the_exact_message()
    {
        var request = new SkillAliasGroupRequest(".NET", ["C#"]);

        Result<SkillAliasGroupResponse> result = await _handler.HandleAsync(
            new UpdateSkillAliasGroupCommand(SkillAliasGroupId.New().Value, request), TestContext.Current.CancellationToken);

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Code.ShouldBe("SkillAliases.GroupNotFound");
        error.Type.ShouldBe(ErrorType.NotFound);
        error.Message.ShouldBe("This alias group no longer exists.");
        await _change.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Editing_a_group_with_an_empty_id_returns_not_found()
    {
        Result<SkillAliasGroupResponse> result = await _handler.HandleAsync(
            new UpdateSkillAliasGroupCommand(Guid.Empty, new SkillAliasGroupRequest(".NET", ["C#"])),
            TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().Type.ShouldBe(ErrorType.NotFound);
    }

    private Task<Result<SkillAliasGroupResponse>> Update(
        SkillAliasGroup group, string canonical, params string[] aliases) =>
        _handler.HandleAsync(
            new UpdateSkillAliasGroupCommand(group.Id.Value, new SkillAliasGroupRequest(canonical, aliases)),
            TestContext.Current.CancellationToken);

    private SkillAliasGroup GivenStoredGroup(SkillAliasGroup group)
    {
        _repository.FindAsync(group.Id, Arg.Any<CancellationToken>()).Returns(group);
        GivenGroups(group);
        return group;
    }

    private void GivenGroups(params SkillAliasGroup[] groups) =>
        _repository.ListAsync(Arg.Any<CancellationToken>()).Returns(groups);
}
