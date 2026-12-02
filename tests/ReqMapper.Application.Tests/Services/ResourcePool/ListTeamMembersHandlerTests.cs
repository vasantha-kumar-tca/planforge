using ReqMapper.Application.Contracts.Repositories.ResourcePool;
using ReqMapper.Application.Models.ResourcePool;
using ReqMapper.Application.Services.ResourcePool;
using ReqMapper.Application.Tests.TestData;
using ReqMapper.Domain.ResourcePool;

namespace ReqMapper.Application.Tests.Services.ResourcePool;

public sealed class ListTeamMembersHandlerTests
{
    private readonly ITeamMemberRepository _repository = Substitute.For<ITeamMemberRepository>();
    private readonly ListTeamMembersHandler _handler;

    public ListTeamMembersHandlerTests() => _handler = new ListTeamMembersHandler(_repository);

    [Fact]
    public async Task Listing_orders_members_by_name_ignoring_case()
    {
        GivenMembers(
            MemberBuilder.Valid("tomas"),
            MemberBuilder.Valid("Sofia"),
            MemberBuilder.Valid("aisha"),
            MemberBuilder.Valid("Rahul"));

        IReadOnlyList<TeamMemberResponse> result = await _handler.HandleAsync(TestContext.Current.CancellationToken);

        result.Select(member => member.Name).ShouldBe(["aisha", "Rahul", "Sofia", "tomas"]);
    }

    [Fact]
    public async Task Listing_orders_members_with_the_same_name_by_id()
    {
        TeamMember first = MemberBuilder.Valid("Rahul");
        TeamMember second = MemberBuilder.Valid("rahul");
        TeamMember third = MemberBuilder.Valid("RAHUL");
        GivenMembers(third, first, second);

        IReadOnlyList<TeamMemberResponse> result = await _handler.HandleAsync(TestContext.Current.CancellationToken);

        result.Select(member => member.Id).ShouldBe(
            new[] { first, second, third }.Select(member => member.Id.Value).Order());
    }

    [Fact]
    public async Task Listing_with_no_members_returns_an_empty_list()
    {
        GivenMembers();

        IReadOnlyList<TeamMemberResponse> result = await _handler.HandleAsync(TestContext.Current.CancellationToken);

        result.ShouldBeEmpty();
    }

    private void GivenMembers(params TeamMember[] members) =>
        _repository.ListAsync(Arg.Any<CancellationToken>()).Returns(members);
}
