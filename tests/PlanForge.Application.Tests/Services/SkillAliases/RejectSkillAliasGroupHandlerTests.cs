using Microsoft.Extensions.Time.Testing;
using PlanForge.Application.Contracts.Repositories.SkillAliases;
using PlanForge.Application.Models.SkillAliases;
using PlanForge.Application.Services.SkillAliases;
using PlanForge.Application.Tests.TestData;
using PlanForge.Domain.Results;
using PlanForge.Domain.SkillAliases;

namespace PlanForge.Application.Tests.Services.SkillAliases;

public sealed class RejectSkillAliasGroupHandlerTests
{
    private static readonly DateTimeOffset _rejectedAt = GroupBuilder.CreatedAt.AddDays(1);

    private readonly ISkillAliasGroupRepository _repository = Substitute.For<ISkillAliasGroupRepository>();
    private readonly RejectSkillAliasGroupHandler _handler;

    public RejectSkillAliasGroupHandlerTests() =>
        _handler = new RejectSkillAliasGroupHandler(_repository, new FakeTimeProvider(_rejectedAt));

    [Fact]
    public async Task Rejecting_a_suggested_group_keeps_it_as_rejected_and_saves()
    {
        SkillAliasGroup group = GivenStoredGroup(GroupBuilder.Suggested(".NET", "C#"));

        Result<SkillAliasGroupResponse> result = await Reject(group);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Status.ShouldBe("Rejected");
        group.UpdatedAt.ShouldBe(_rejectedAt);
        _repository.DidNotReceive().Remove(Arg.Any<SkillAliasGroup>());
        await _repository.Received(1).SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData(SkillAliasGroupStatus.Confirmed)]
    [InlineData(SkillAliasGroupStatus.Rejected)]
    public async Task Rejecting_a_group_that_is_not_suggested_gives_not_suggested_and_saves_nothing(
        SkillAliasGroupStatus status)
    {
        SkillAliasGroup group = GivenStoredGroup(status == SkillAliasGroupStatus.Confirmed
            ? GroupBuilder.Confirmed(".NET", "C#")
            : GroupBuilder.Rejected(".NET", "C#"));

        Result<SkillAliasGroupResponse> result = await Reject(group);

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Code.ShouldBe("SkillAliases.NotSuggested");
        error.Type.ShouldBe(ErrorType.Conflict);
        error.Message.ShouldBe("Only a suggested group can be confirmed or rejected.");
        group.Status.ShouldBe(status);
        await _repository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Rejecting_an_unknown_group_or_another_owners_group_returns_not_found()
    {
        Result<SkillAliasGroupResponse> result = await _handler.HandleAsync(
            new RejectSkillAliasGroupCommand(SkillAliasGroupId.New().Value), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().Code.ShouldBe("SkillAliases.GroupNotFound");
        await _repository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Rejecting_a_group_with_an_empty_id_returns_not_found()
    {
        Result<SkillAliasGroupResponse> result = await _handler.HandleAsync(
            new RejectSkillAliasGroupCommand(Guid.Empty), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().Type.ShouldBe(ErrorType.NotFound);
    }

    private Task<Result<SkillAliasGroupResponse>> Reject(SkillAliasGroup group) =>
        _handler.HandleAsync(new RejectSkillAliasGroupCommand(group.Id.Value), TestContext.Current.CancellationToken);

    private SkillAliasGroup GivenStoredGroup(SkillAliasGroup group)
    {
        _repository.FindAsync(group.Id, Arg.Any<CancellationToken>()).Returns(group);
        return group;
    }
}
