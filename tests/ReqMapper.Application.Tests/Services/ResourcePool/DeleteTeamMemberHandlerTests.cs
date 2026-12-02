using ReqMapper.Application.Contracts.Repositories.ResourcePool;
using ReqMapper.Application.Models.ResourcePool;
using ReqMapper.Application.Services.ResourcePool;
using ReqMapper.Application.Tests.TestData;
using ReqMapper.Domain.ResourcePool;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Tests.Services.ResourcePool;

public sealed class DeleteTeamMemberHandlerTests
{
    private readonly ITeamMemberRepository _repository = Substitute.For<ITeamMemberRepository>();
    private readonly DeleteTeamMemberHandler _handler;

    public DeleteTeamMemberHandlerTests() => _handler = new DeleteTeamMemberHandler(_repository);

    [Fact]
    public async Task Deleting_a_member_removes_it_and_saves()
    {
        TeamMember member = MemberBuilder.Valid();
        _repository.FindAsync(member.Id, Arg.Any<CancellationToken>()).Returns(member);

        Result result = await _handler.HandleAsync(
            new DeleteTeamMemberCommand(member.Id.Value), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        _repository.Received(1).Remove(member);
        await _repository.Received(1).SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Deleting_an_unknown_member_returns_not_found_and_removes_nothing()
    {
        Result result = await _handler.HandleAsync(
            new DeleteTeamMemberCommand(MemberId.New().Value), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().Type.ShouldBe(ErrorType.NotFound);
        _repository.DidNotReceiveWithAnyArgs().Remove(default!);
        await _repository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Deleting_a_member_with_an_empty_id_returns_not_found()
    {
        Result result = await _handler.HandleAsync(
            new DeleteTeamMemberCommand(Guid.Empty), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().Type.ShouldBe(ErrorType.NotFound);
        _repository.DidNotReceiveWithAnyArgs().Remove(default!);
    }
}
