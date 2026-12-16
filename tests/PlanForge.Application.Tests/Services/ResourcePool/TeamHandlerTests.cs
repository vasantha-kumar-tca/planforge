using PlanForge.Application.Contracts.Repositories.ResourcePool;
using PlanForge.Application.Contracts.Services.Ownership;
using PlanForge.Application.Models.ResourcePool;
using PlanForge.Application.Services.ResourcePool;
using PlanForge.Application.Tests.TestData;
using PlanForge.Domain.ResourcePool;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Tests.Services.ResourcePool;

public sealed class TeamHandlerTests
{
    private readonly ITeamRepository _teams = Substitute.For<ITeamRepository>();
    private readonly ITeamMemberRepository _members = Substitute.For<ITeamMemberRepository>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly Team _platform = Team.Create(MemberBuilder.Owner, TeamName.Create("Platform").Value);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public TeamHandlerTests()
    {
        _currentUser.Id.Returns(MemberBuilder.Owner);
        _teams.FindAsync(_platform.Id, Arg.Any<CancellationToken>()).Returns(_platform);
        _teams.TrySaveChangesAsync(Arg.Any<CancellationToken>()).Returns(true);
        _members.ListByTeamAsync(_platform.Id, Arg.Any<CancellationToken>()).Returns([]);
    }

    [Fact]
    public async Task Creating_a_team_saves_it_with_no_members()
    {
        Result<TeamResponse> result = await new CreateTeamHandler(_teams, _currentUser).HandleAsync(new TeamNameRequest("  Data  "), Token);

        result.Value.Name.ShouldBe("Data");
        result.Value.MemberCount.ShouldBe(0);
        _teams.Received().Add(Arg.Is<Team>(team => team.OwnerId == MemberBuilder.Owner));
        await _teams.Received().TrySaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Creating_a_team_without_a_name_fails_and_saves_nothing(string name)
    {
        Result<TeamResponse> result = await new CreateTeamHandler(_teams, _currentUser).HandleAsync(new TeamNameRequest(name), Token);

        result.Errors.ShouldHaveSingleItem().ShouldBe(ResourcePoolErrors.TeamNameRequired);
        _teams.DidNotReceive().Add(Arg.Any<Team>());
    }

    [Fact]
    public async Task Creating_a_team_with_a_name_of_exactly_the_limit_works_and_one_more_fails()
    {
        var handler = new CreateTeamHandler(_teams, _currentUser);

        Result<TeamResponse> atLimit = await handler.HandleAsync(new TeamNameRequest(new string('a', ResourcePoolLimits.MaxTeamNameLength)), Token);
        Result<TeamResponse> over = await handler.HandleAsync(new TeamNameRequest(new string('a', ResourcePoolLimits.MaxTeamNameLength + 1)), Token);

        atLimit.IsSuccess.ShouldBeTrue();
        over.Errors.ShouldHaveSingleItem().ShouldBe(ResourcePoolErrors.TeamNameTooLong);
    }

    [Fact]
    public async Task Creating_a_team_with_a_name_in_use_in_another_case_fails_and_saves_nothing()
    {
        _teams.NameExistsAsync(Arg.Any<TeamName>(), null, Arg.Any<CancellationToken>()).Returns(true);

        Result<TeamResponse> result = await new CreateTeamHandler(_teams, _currentUser).HandleAsync(new TeamNameRequest("PLATFORM"), Token);

        result.Errors.ShouldHaveSingleItem().Code.ShouldBe("ResourcePool.DuplicateTeamName");
        _teams.DidNotReceive().Add(Arg.Any<Team>());
        await _teams.DidNotReceive().TrySaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Renaming_a_team_changes_its_name_and_reports_its_member_count()
    {
        _members.ListByTeamAsync(_platform.Id, Arg.Any<CancellationToken>()).Returns([MemberBuilder.Valid(), MemberBuilder.Valid("Aisha")]);

        Result<TeamResponse> result = await new RenameTeamHandler(_teams, _members).HandleAsync(
            new RenameTeamCommand(_platform.Id.Value, new TeamNameRequest("Core")), Token);

        result.Value.ShouldBe(new TeamResponse(_platform.Id.Value, "Core", 2));
        await _teams.Received().TrySaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Renaming_a_team_to_a_name_another_team_has_fails_and_keeps_the_name()
    {
        _teams.NameExistsAsync(Arg.Any<TeamName>(), _platform.Id, Arg.Any<CancellationToken>()).Returns(true);

        Result<TeamResponse> result = await new RenameTeamHandler(_teams, _members).HandleAsync(
            new RenameTeamCommand(_platform.Id.Value, new TeamNameRequest("data")), Token);

        result.Errors.ShouldHaveSingleItem().Code.ShouldBe("ResourcePool.DuplicateTeamName");
        _platform.Name.DisplayName.ShouldBe("Platform");
        await _teams.DidNotReceive().TrySaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Creating_a_team_whose_name_is_taken_while_saving_fails_on_the_name()
    {
        _teams.TrySaveChangesAsync(Arg.Any<CancellationToken>()).Returns(false);

        Result<TeamResponse> result = await new CreateTeamHandler(_teams, _currentUser).HandleAsync(new TeamNameRequest("Data"), Token);

        result.Errors.ShouldHaveSingleItem().ShouldBe(ResourcePoolErrors.DuplicateTeamName(TeamName.Create("Data").Value));
    }

    [Fact]
    public async Task Renaming_a_team_to_a_name_taken_while_saving_fails_on_the_name()
    {
        _teams.TrySaveChangesAsync(Arg.Any<CancellationToken>()).Returns(false);

        Result<TeamResponse> result = await new RenameTeamHandler(_teams, _members).HandleAsync(
            new RenameTeamCommand(_platform.Id.Value, new TeamNameRequest("Core")), Token);

        result.Errors.ShouldHaveSingleItem().ShouldBe(ResourcePoolErrors.DuplicateTeamName(TeamName.Create("Core").Value));
    }

    [Fact]
    public async Task Renaming_an_unknown_team_is_not_found()
    {
        Guid unknown = Guid.NewGuid();

        Result<TeamResponse> result = await new RenameTeamHandler(_teams, _members).HandleAsync(
            new RenameTeamCommand(unknown, new TeamNameRequest("Core")), Token);

        result.Errors.ShouldHaveSingleItem().ShouldBe(ResourcePoolErrors.TeamNotFound(unknown));
    }

    [Fact]
    public async Task Deleting_a_team_keeps_its_members_with_no_team()
    {
        TeamMember member = MemberBuilder.Valid();
        member.AssignToTeam(_platform.Id);
        _members.ListByTeamAsync(_platform.Id, Arg.Any<CancellationToken>()).Returns([member]);

        Result result = await new DeleteTeamHandler(_teams, _members).HandleAsync(new DeleteTeamCommand(_platform.Id.Value), Token);

        result.IsSuccess.ShouldBeTrue();
        member.TeamId.ShouldBeNull();
        _teams.Received().Remove(_platform);
        _members.DidNotReceive().Remove(Arg.Any<TeamMember>());
    }

    [Fact]
    public async Task Deleting_an_unknown_team_is_not_found_and_removes_nothing()
    {
        Result result = await new DeleteTeamHandler(_teams, _members).HandleAsync(new DeleteTeamCommand(Guid.NewGuid()), Token);

        result.Errors.ShouldHaveSingleItem().Code.ShouldBe("ResourcePool.TeamNotFound");
        _teams.DidNotReceive().Remove(Arg.Any<Team>());
    }

    [Fact]
    public async Task Setting_the_members_moves_the_listed_ones_in_and_clears_the_ones_left_out()
    {
        TeamMember stays = MemberBuilder.Valid("Stays");
        TeamMember leaves = MemberBuilder.Valid("Leaves");
        TeamMember arrives = MemberBuilder.Valid("Arrives");
        Team other = Team.Create(MemberBuilder.Owner, TeamName.Create("Data").Value);
        stays.AssignToTeam(_platform.Id);
        leaves.AssignToTeam(_platform.Id);
        arrives.AssignToTeam(other.Id);
        _members.ListByTeamAsync(_platform.Id, Arg.Any<CancellationToken>()).Returns([stays, leaves]);
        _members.ListByIdsAsync(Arg.Any<IReadOnlyList<MemberId>>(), Arg.Any<CancellationToken>()).Returns([stays, arrives]);

        Result<TeamResponse> result = await new SetTeamMembersHandler(_teams, _members).HandleAsync(
            new SetTeamMembersCommand(_platform.Id.Value, new SetTeamMembersRequest([stays.Id.Value, arrives.Id.Value])), Token);

        result.Value.MemberCount.ShouldBe(2);
        stays.TeamId.ShouldBe(_platform.Id);
        arrives.TeamId.ShouldBe(_platform.Id);
        leaves.TeamId.ShouldBeNull();
        await _members.Received().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Setting_an_empty_list_clears_the_team()
    {
        TeamMember leaves = MemberBuilder.Valid();
        leaves.AssignToTeam(_platform.Id);
        _members.ListByTeamAsync(_platform.Id, Arg.Any<CancellationToken>()).Returns([leaves]);
        _members.ListByIdsAsync(Arg.Any<IReadOnlyList<MemberId>>(), Arg.Any<CancellationToken>()).Returns([]);

        Result<TeamResponse> result = await new SetTeamMembersHandler(_teams, _members).HandleAsync(
            new SetTeamMembersCommand(_platform.Id.Value, new SetTeamMembersRequest([])), Token);

        result.Value.MemberCount.ShouldBe(0);
        leaves.TeamId.ShouldBeNull();
    }

    [Fact]
    public async Task Setting_a_list_with_an_unknown_member_changes_nothing()
    {
        TeamMember known = MemberBuilder.Valid();
        Guid unknown = Guid.NewGuid();
        _members.ListByIdsAsync(Arg.Any<IReadOnlyList<MemberId>>(), Arg.Any<CancellationToken>()).Returns([known]);

        Result<TeamResponse> result = await new SetTeamMembersHandler(_teams, _members).HandleAsync(
            new SetTeamMembersCommand(_platform.Id.Value, new SetTeamMembersRequest([known.Id.Value, unknown])), Token);

        result.Errors.ShouldHaveSingleItem().ShouldBe(ResourcePoolErrors.UnknownTeamMember(unknown));
        known.TeamId.ShouldBeNull();
        await _members.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Setting_exactly_the_most_members_a_team_can_have_is_accepted()
    {
        TeamMember[] chosen = [.. Enumerable.Range(0, ResourcePoolLimits.MaxMembersPerTeam).Select(_ => MemberBuilder.Valid())];
        _members.ListByTeamAsync(_platform.Id, Arg.Any<CancellationToken>()).Returns([]);
        _members.ListByIdsAsync(Arg.Any<IReadOnlyList<MemberId>>(), Arg.Any<CancellationToken>()).Returns(chosen);

        Result<TeamResponse> result = await new SetTeamMembersHandler(_teams, _members).HandleAsync(
            new SetTeamMembersCommand(_platform.Id.Value, new SetTeamMembersRequest([.. chosen.Select(member => member.Id.Value)])), Token);

        result.Value.MemberCount.ShouldBe(ResourcePoolLimits.MaxMembersPerTeam);
    }

    [Fact]
    public async Task Setting_one_member_more_than_a_team_can_have_changes_nothing_and_loads_no_members()
    {
        Guid[] tooMany = [.. Enumerable.Range(0, ResourcePoolLimits.MaxMembersPerTeam + 1).Select(_ => Guid.NewGuid())];

        Result<TeamResponse> result = await new SetTeamMembersHandler(_teams, _members).HandleAsync(
            new SetTeamMembersCommand(_platform.Id.Value, new SetTeamMembersRequest(tooMany)), Token);

        result.Errors.ShouldHaveSingleItem().ShouldBe(ResourcePoolErrors.TooManyTeamMembers);
        await _members.DidNotReceive().ListByIdsAsync(Arg.Any<IReadOnlyList<MemberId>>(), Arg.Any<CancellationToken>());
        await _members.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Listing_teams_orders_them_by_name_ignoring_case_with_their_member_counts()
    {
        Team data = Team.Create(MemberBuilder.Owner, TeamName.Create("data").Value);
        _teams.ListWithMemberCountsAsync(Arg.Any<CancellationToken>()).Returns([new TeamWithMemberCount(_platform, 3), new TeamWithMemberCount(data, 0)]);

        IReadOnlyList<TeamResponse> result = await new ListTeamsHandler(_teams).HandleAsync(Token);

        result.Select(team => (team.Name, team.MemberCount)).ShouldBe([("data", 0), ("Platform", 3)]);
    }
}
