using Microsoft.Extensions.Time.Testing;
using ReqMapper.Application.Contracts.Repositories.SkillAliases;
using ReqMapper.Application.Models.SkillAliases;
using ReqMapper.Application.Services.SkillAliases;
using ReqMapper.Application.Tests.TestData;
using ReqMapper.Domain.Results;
using ReqMapper.Domain.SkillAliases;

namespace ReqMapper.Application.Tests.Services.SkillAliases;

public sealed class ConfirmSkillAliasGroupHandlerTests
{
    private static readonly DateTimeOffset _confirmedAt = GroupBuilder.CreatedAt.AddDays(1);

    private readonly ISkillAliasGroupRepository _repository = Substitute.For<ISkillAliasGroupRepository>();
    private readonly IConfirmedGroupsChange _change = Substitute.For<IConfirmedGroupsChange>();
    private readonly FakeTimeProvider _time = new(_confirmedAt);
    private readonly ConfirmSkillAliasGroupHandler _handler;

    public ConfirmSkillAliasGroupHandlerTests()
    {
        _repository.BeginConfirmedGroupsChangeAsync(Arg.Any<CancellationToken>()).Returns(_change);
        GivenGroups();
        _handler = new ConfirmSkillAliasGroupHandler(_repository, _time);
    }

    [Fact]
    public async Task Confirming_a_suggested_group_makes_it_confirmed_and_saves()
    {
        SkillAliasGroup group = GivenStoredGroup(GroupBuilder.Suggested(".NET", "C#"));

        Result<SkillAliasGroupResponse> result = await Confirm(group);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Status.ShouldBe("Confirmed");
        group.Status.ShouldBe(SkillAliasGroupStatus.Confirmed);
        group.UpdatedAt.ShouldBe(_confirmedAt);
        await _change.Received(1).CommitAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task A_group_edited_and_then_confirmed_keeps_the_edited_members()
    {
        SkillAliasGroup group = GivenStoredGroup(GroupBuilder.Suggested(".NET", "C#"));
        var update = new UpdateSkillAliasGroupHandler(_repository, _time);
        await update.HandleAsync(
            new UpdateSkillAliasGroupCommand(group.Id.Value, new SkillAliasGroupRequest("Dotnet", ["C#", "F#"])),
            TestContext.Current.CancellationToken);

        Result<SkillAliasGroupResponse> result = await Confirm(group);

        result.Value.CanonicalName.ShouldBe("Dotnet");
        result.Value.Aliases.ShouldBe(["C#", "F#"]);
        result.Value.Status.ShouldBe("Confirmed");
    }

    [Fact]
    public async Task Confirming_a_group_with_a_name_from_another_confirmed_group_gives_a_conflict_with_the_exact_message()
    {
        SkillAliasGroup group = GivenStoredGroup(GroupBuilder.Suggested("Csharp", "C#"));
        GivenGroups(group, GroupBuilder.Confirmed(".NET", "C#"));

        Result<SkillAliasGroupResponse> result = await Confirm(group);

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Code.ShouldBe("SkillAliases.SkillAlreadyInConfirmedGroup");
        error.Type.ShouldBe(ErrorType.Conflict);
        error.Message.ShouldBe("'C#' is already in the confirmed group '.NET'.");
        await _change.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Rejected_groups_and_other_suggestions_do_not_block_confirming()
    {
        SkillAliasGroup group = GivenStoredGroup(GroupBuilder.Suggested(".NET", "C#"));
        GivenGroups(group, GroupBuilder.Rejected(".NET", "C#"), GroupBuilder.Suggested("Csharp", "C#"));

        Result<SkillAliasGroupResponse> result = await Confirm(group);

        result.IsSuccess.ShouldBeTrue();
    }

    [Theory]
    [InlineData(SkillAliasGroupStatus.Confirmed)]
    [InlineData(SkillAliasGroupStatus.Rejected)]
    public async Task Confirming_a_group_that_is_not_suggested_gives_not_suggested_with_the_exact_message(
        SkillAliasGroupStatus status)
    {
        SkillAliasGroup group = GivenStoredGroup(status == SkillAliasGroupStatus.Confirmed
            ? GroupBuilder.Confirmed(".NET", "C#")
            : GroupBuilder.Rejected(".NET", "C#"));
        GivenGroups(group, GroupBuilder.Confirmed("Dotnet", "C#"));

        Result<SkillAliasGroupResponse> result = await Confirm(group);

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Code.ShouldBe("SkillAliases.NotSuggested");
        error.Type.ShouldBe(ErrorType.Conflict);
        error.Message.ShouldBe("Only a suggested group can be confirmed or rejected.");
        await _change.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Confirming_an_unknown_group_or_another_owners_group_returns_not_found()
    {
        Result<SkillAliasGroupResponse> result = await _handler.HandleAsync(
            new ConfirmSkillAliasGroupCommand(SkillAliasGroupId.New().Value), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().Code.ShouldBe("SkillAliases.GroupNotFound");
        await _change.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Confirming_a_group_with_an_empty_id_returns_not_found()
    {
        Result<SkillAliasGroupResponse> result = await _handler.HandleAsync(
            new ConfirmSkillAliasGroupCommand(Guid.Empty), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().Type.ShouldBe(ErrorType.NotFound);
    }

    private Task<Result<SkillAliasGroupResponse>> Confirm(SkillAliasGroup group) =>
        _handler.HandleAsync(new ConfirmSkillAliasGroupCommand(group.Id.Value), TestContext.Current.CancellationToken);

    private SkillAliasGroup GivenStoredGroup(SkillAliasGroup group)
    {
        _repository.FindAsync(group.Id, Arg.Any<CancellationToken>()).Returns(group);
        GivenGroups(group);
        return group;
    }

    private void GivenGroups(params SkillAliasGroup[] groups) =>
        _repository.ListAsync(Arg.Any<CancellationToken>()).Returns(groups);
}
