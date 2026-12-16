using PlanForge.Application.Contracts.Repositories.ResourcePool;
using PlanForge.Application.Models.ResourcePool;
using PlanForge.Application.Services.ResourcePool;
using PlanForge.Application.Tests.TestData;
using PlanForge.Domain.ResourcePool;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Tests.Services.ResourcePool;

public sealed class GetTeamMemberHandlerTests
{
    private readonly ITeamMemberRepository _repository = Substitute.For<ITeamMemberRepository>();
    private readonly ITeamRepository _teams = Substitute.For<ITeamRepository>();
    private readonly GetTeamMemberHandler _handler;

    public GetTeamMemberHandlerTests() => _handler = new GetTeamMemberHandler(_repository, _teams);

    [Fact]
    public async Task Getting_a_known_member_returns_it_with_its_skills()
    {
        TeamMember member = MemberBuilder.Valid("Sofia Rossi", 36m, new SkillEntry("Angular", 5), new SkillEntry("CSS", 4));
        _repository.FindAsync(member.Id, Arg.Any<CancellationToken>()).Returns(member);

        Result<TeamMemberResponse> result = await _handler.HandleAsync(
            new GetTeamMemberQuery(member.Id.Value), TestContext.Current.CancellationToken);

        result.Value.Id.ShouldBe(member.Id.Value);
        result.Value.Name.ShouldBe("Sofia Rossi");
        result.Value.WeeklyCapacityHours.ShouldBe(36m);
        result.Value.Skills.ShouldBe([new MemberSkillResponse("Angular", 5, null), new MemberSkillResponse("CSS", 4, null)]);
    }

    [Fact]
    public async Task Getting_a_member_in_a_team_returns_the_team_name()
    {
        Team platform = Team.Create(MemberBuilder.Owner, TeamName.Create("Platform").Value);
        TeamMember member = MemberBuilder.Valid("Sofia Rossi");
        member.AssignToTeam(platform.Id);
        _repository.FindAsync(member.Id, Arg.Any<CancellationToken>()).Returns(member);
        _teams.FindAsync(platform.Id, Arg.Any<CancellationToken>()).Returns(platform);

        Result<TeamMemberResponse> result = await _handler.HandleAsync(
            new GetTeamMemberQuery(member.Id.Value), TestContext.Current.CancellationToken);

        result.Value.TeamId.ShouldBe(platform.Id.Value);
        result.Value.TeamName.ShouldBe("Platform");
    }

    [Fact]
    public async Task Getting_an_unknown_member_returns_not_found_naming_the_id()
    {
        var unknown = MemberId.New();

        Result<TeamMemberResponse> result = await _handler.HandleAsync(
            new GetTeamMemberQuery(unknown.Value), TestContext.Current.CancellationToken);

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Type.ShouldBe(ErrorType.NotFound);
        error.Message.ShouldContain(unknown.Value.ToString());
    }

    [Fact]
    public async Task Getting_a_member_with_an_empty_id_returns_not_found_without_asking_the_repository()
    {
        Result<TeamMemberResponse> result = await _handler.HandleAsync(
            new GetTeamMemberQuery(Guid.Empty), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().Type.ShouldBe(ErrorType.NotFound);
        await _repository.DidNotReceiveWithAnyArgs().FindAsync(default, CancellationToken.None);
    }
}
