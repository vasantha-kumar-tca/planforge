using PlanForge.Application.Contracts.Repositories.SkillAliases;
using PlanForge.Application.Models.SkillAliases;
using PlanForge.Application.Services.SkillAliases;
using PlanForge.Application.Tests.TestData;
using PlanForge.Domain.Results;
using PlanForge.Domain.SkillAliases;

namespace PlanForge.Application.Tests.Services.SkillAliases;

public sealed class DeleteSkillAliasGroupHandlerTests
{
    private readonly ISkillAliasGroupRepository _repository = Substitute.For<ISkillAliasGroupRepository>();
    private readonly DeleteSkillAliasGroupHandler _handler;

    public DeleteSkillAliasGroupHandlerTests() => _handler = new DeleteSkillAliasGroupHandler(_repository);

    [Theory]
    [InlineData(SkillAliasGroupStatus.Suggested)]
    [InlineData(SkillAliasGroupStatus.Confirmed)]
    [InlineData(SkillAliasGroupStatus.Rejected)]
    public async Task Deleting_a_group_of_any_status_removes_it_and_saves(SkillAliasGroupStatus status)
    {
        SkillAliasGroup group = status switch
        {
            SkillAliasGroupStatus.Suggested => GroupBuilder.Suggested(".NET", "C#"),
            SkillAliasGroupStatus.Confirmed => GroupBuilder.Confirmed(".NET", "C#"),
            _ => GroupBuilder.Rejected(".NET", "C#"),
        };
        _repository.FindAsync(group.Id, Arg.Any<CancellationToken>()).Returns(group);

        Result result = await _handler.HandleAsync(
            new DeleteSkillAliasGroupCommand(group.Id.Value), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        _repository.Received(1).Remove(group);
        await _repository.Received(1).SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Deleting_an_unknown_group_or_another_owners_group_returns_not_found_and_saves_nothing()
    {
        Result result = await _handler.HandleAsync(
            new DeleteSkillAliasGroupCommand(SkillAliasGroupId.New().Value), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().Code.ShouldBe("SkillAliases.GroupNotFound");
        _repository.DidNotReceive().Remove(Arg.Any<SkillAliasGroup>());
        await _repository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Deleting_a_group_with_an_empty_id_returns_not_found()
    {
        Result result = await _handler.HandleAsync(
            new DeleteSkillAliasGroupCommand(Guid.Empty), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().Type.ShouldBe(ErrorType.NotFound);
    }
}
