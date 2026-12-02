using Microsoft.Extensions.Time.Testing;
using ReqMapper.Application.Contracts.Repositories.SkillAliases;
using ReqMapper.Application.Contracts.Services.Ownership;
using ReqMapper.Application.Models.SkillAliases;
using ReqMapper.Application.Services.SkillAliases;
using ReqMapper.Application.Tests.TestData;
using ReqMapper.Domain.Results;
using ReqMapper.Domain.SkillAliases;

namespace ReqMapper.Application.Tests.Services.SkillAliases;

public sealed class CreateConfirmedSkillAliasGroupHandlerTests
{
    private readonly ISkillAliasGroupRepository _repository = Substitute.For<ISkillAliasGroupRepository>();
    private readonly IConfirmedGroupsChange _change = Substitute.For<IConfirmedGroupsChange>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly CreateConfirmedSkillAliasGroupHandler _handler;

    public CreateConfirmedSkillAliasGroupHandlerTests()
    {
        _currentUser.Id.Returns(MemberBuilder.Owner);
        _repository.BeginConfirmedGroupsChangeAsync(Arg.Any<CancellationToken>()).Returns(_change);
        GivenGroups();
        _handler = new CreateConfirmedSkillAliasGroupHandler(
            _repository, _currentUser, new FakeTimeProvider(GroupBuilder.CreatedAt));
    }

    [Fact]
    public async Task Creating_a_group_stores_it_as_confirmed_for_the_current_user_and_saves()
    {
        var request = new SkillAliasGroupRequest(".NET", ["C#", "ASP.NET Core"]);

        Result<SkillAliasGroupResponse> result = await _handler.HandleAsync(request, TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        result.Value.CanonicalName.ShouldBe(".NET");
        result.Value.Aliases.ShouldBe(["C#", "ASP.NET Core"]);
        result.Value.Status.ShouldBe("Confirmed");
        _repository.Received(1).Add(Arg.Is<SkillAliasGroup>(group =>
            group.Id.Value == result.Value.Id
            && group.OwnerId == MemberBuilder.Owner
            && group.Status == SkillAliasGroupStatus.Confirmed
            && group.CreatedAt == GroupBuilder.CreatedAt));
        await _change.Received(1).CommitAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Suggested_and_rejected_groups_do_not_block_a_new_confirmed_group()
    {
        GivenGroups(GroupBuilder.Suggested(".NET", "C#"), GroupBuilder.Rejected(".NET", "C#"));

        Result<SkillAliasGroupResponse> result = await _handler.HandleAsync(
            new SkillAliasGroupRequest(".NET", ["C#"]), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task A_name_already_in_a_confirmed_group_gives_a_conflict_with_the_exact_message_and_saves_nothing()
    {
        GivenGroups(GroupBuilder.Confirmed(".NET", "ASP.NET Core"));

        Result<SkillAliasGroupResponse> result = await _handler.HandleAsync(
            new SkillAliasGroupRequest("Csharp", [" c# ", "asp.net core"]), TestContext.Current.CancellationToken);

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Code.ShouldBe("SkillAliases.SkillAlreadyInConfirmedGroup");
        error.Type.ShouldBe(ErrorType.Conflict);
        error.Message.ShouldBe("'asp.net core' is already in the confirmed group '.NET'.");
        await AssertNothingSaved();
    }

    [Fact]
    public async Task The_conflict_message_names_the_skill_as_typed_and_the_group_by_its_canonical_name()
    {
        GivenGroups(GroupBuilder.Confirmed(".NET", "C#"));

        Result<SkillAliasGroupResponse> result = await _handler.HandleAsync(
            new SkillAliasGroupRequest("C#", ["Csharp"]), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().Message.ShouldBe("'C#' is already in the confirmed group '.NET'.");
    }

    [Fact]
    public async Task A_group_without_aliases_fails_validation_and_saves_nothing()
    {
        Result<SkillAliasGroupResponse> result = await _handler.HandleAsync(
            new SkillAliasGroupRequest(".NET", []), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().Code.ShouldBe("SkillAliases.AliasesRequired");
        await AssertNothingSaved();
    }

    [Fact]
    public async Task A_missing_alias_list_is_treated_as_empty()
    {
        Result<SkillAliasGroupResponse> result = await _handler.HandleAsync(
            new SkillAliasGroupRequest(".NET", null), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().Code.ShouldBe("SkillAliases.AliasesRequired");
    }

    [Fact]
    public async Task A_blank_canonical_name_and_a_duplicate_alias_are_both_reported_with_their_targets()
    {
        Result<SkillAliasGroupResponse> result = await _handler.HandleAsync(
            new SkillAliasGroupRequest(" ", ["C#", "c#"]), TestContext.Current.CancellationToken);

        result.Errors.Select(error => error.Target).ShouldBe(["CanonicalName", "Aliases[1]"]);
        await AssertNothingSaved();
    }

    [Fact]
    public async Task More_than_the_maximum_number_of_aliases_fails_validation()
    {
        string[] aliases = [.. Enumerable.Range(1, SkillAliasLimits.MaxAliases + 1).Select(number => $"Skill {number}")];

        Result<SkillAliasGroupResponse> result = await _handler.HandleAsync(
            new SkillAliasGroupRequest(".NET", aliases), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().Code.ShouldBe("SkillAliases.TooManyAliases");
    }

    private async Task AssertNothingSaved()
    {
        _repository.DidNotReceive().Add(Arg.Any<SkillAliasGroup>());
        await _change.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    private void GivenGroups(params SkillAliasGroup[] groups) =>
        _repository.ListAsync(Arg.Any<CancellationToken>()).Returns(groups);
}
