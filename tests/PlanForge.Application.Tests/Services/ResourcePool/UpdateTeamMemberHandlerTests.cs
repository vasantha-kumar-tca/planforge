using PlanForge.Application.Contracts.Repositories.ResourcePool;
using PlanForge.Application.Models.ResourcePool;
using PlanForge.Application.Services.ResourcePool;
using PlanForge.Application.Tests.TestData;
using PlanForge.Domain.ResourcePool;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Tests.Services.ResourcePool;

public sealed class UpdateTeamMemberHandlerTests
{
    private readonly ITeamMemberRepository _repository = Substitute.For<ITeamMemberRepository>();
    private readonly ITeamRepository _teams = Substitute.For<ITeamRepository>();
    private readonly UpdateTeamMemberHandler _handler;
    private readonly TeamMember _member = MemberBuilder.Valid("Rahul Mehta", 40m, new SkillEntry("C#", 5));

    public UpdateTeamMemberHandlerTests()
    {
        _repository.FindAsync(_member.Id, Arg.Any<CancellationToken>()).Returns(_member);
        _handler = new UpdateTeamMemberHandler(_repository, _teams, TestPolicy.Standard, TestPolicy.Experience);
    }

    [Fact]
    public async Task Updating_a_member_replaces_name_capacity_and_skills_and_saves()
    {
        var request = new UpdateTeamMemberRequest("Rahul M.", 32m, [new SkillRequest("Azure", 3), new SkillRequest("SQL", 4)]);

        Result<TeamMemberResponse> result = await _handler.HandleAsync(
            new UpdateTeamMemberCommand(_member.Id.Value, request), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Id.ShouldBe(_member.Id.Value);
        result.Value.Name.ShouldBe("Rahul M.");
        result.Value.WeeklyCapacityHours.ShouldBe(32m);
        result.Value.Skills.ShouldBe([new MemberSkillResponse("Azure", 3, null), new MemberSkillResponse("SQL", 4, null)]);
        await _repository.Received(1).SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Updating_a_member_saves_and_returns_the_years()
    {
        var request = new UpdateTeamMemberRequest("Rahul", 40m, [new SkillRequest("C#", 5, 6)], 8);

        Result<TeamMemberResponse> result = await _handler.HandleAsync(
            new UpdateTeamMemberCommand(_member.Id.Value, request), TestContext.Current.CancellationToken);

        result.Value.YearsOfExperience.ShouldBe(8);
        result.Value.Skills.ShouldBe([new MemberSkillResponse("C#", 5, 6)]);
    }

    [Fact]
    public async Task Updating_a_member_without_years_clears_the_recorded_years()
    {
        TeamMember recorded = MemberBuilder.WithYears(8, new SkillEntry("C#", 5, 6));
        _repository.FindAsync(recorded.Id, Arg.Any<CancellationToken>()).Returns(recorded);
        var request = new UpdateTeamMemberRequest("Rahul", 40m, [new SkillRequest("C#", 5)]);

        Result<TeamMemberResponse> result = await _handler.HandleAsync(
            new UpdateTeamMemberCommand(recorded.Id.Value, request), TestContext.Current.CancellationToken);

        result.Value.YearsOfExperience.ShouldBeNull();
        result.Value.Skills.ShouldBe([new MemberSkillResponse("C#", 5, null)]);
    }

    [Fact]
    public async Task Updating_a_member_with_total_years_outside_the_range_fails_and_saves_nothing()
    {
        var request = new UpdateTeamMemberRequest("Rahul", 40m, [new SkillRequest("C#", 5, 9)], 51);

        Result<TeamMemberResponse> result = await _handler.HandleAsync(
            new UpdateTeamMemberCommand(_member.Id.Value, request), TestContext.Current.CancellationToken);

        result.Errors.Select(error => error.Target)
            .ShouldBe(["YearsOfExperience"]);
        await _repository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Updating_an_unknown_member_returns_not_found_and_saves_nothing()
    {
        var unknown = MemberId.New();
        var request = new UpdateTeamMemberRequest("Rahul", 40m, [new SkillRequest("C#", 5)]);

        Result<TeamMemberResponse> result = await _handler.HandleAsync(
            new UpdateTeamMemberCommand(unknown.Value, request), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().Type.ShouldBe(ErrorType.NotFound);
        await _repository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Updating_a_member_with_an_empty_id_returns_not_found()
    {
        var request = new UpdateTeamMemberRequest("Rahul", 40m, [new SkillRequest("C#", 5)]);

        Result<TeamMemberResponse> result = await _handler.HandleAsync(
            new UpdateTeamMemberCommand(Guid.Empty, request), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().Type.ShouldBe(ErrorType.NotFound);
        await _repository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Updating_a_member_with_invalid_input_fails_keeps_the_member_and_saves_nothing()
    {
        var request = new UpdateTeamMemberRequest("Rahul", 61m, [new SkillRequest("C#", 5)]);

        Result<TeamMemberResponse> result = await _handler.HandleAsync(
            new UpdateTeamMemberCommand(_member.Id.Value, request), TestContext.Current.CancellationToken);

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Code.ShouldBe("ResourcePool.WeeklyCapacityOutOfRange");
        error.Target.ShouldBe("WeeklyCapacityHours");
        _member.WeeklyCapacity.Hours.ShouldBe(40m);
        await _repository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Updating_a_member_can_move_it_to_a_team_and_back_to_none()
    {
        Team team = Team.Create(MemberBuilder.Owner, TeamName.Create("Platform").Value);
        _teams.FindAsync(team.Id, Arg.Any<CancellationToken>()).Returns(team);
        var toTeam = new UpdateTeamMemberRequest("Rahul M.", 32m, [new SkillRequest("Azure", 3)], TeamId: team.Id.Value);
        var toNone = new UpdateTeamMemberRequest("Rahul M.", 32m, [new SkillRequest("Azure", 3)]);

        Result<TeamMemberResponse> moved = await _handler.HandleAsync(new UpdateTeamMemberCommand(_member.Id.Value, toTeam), TestContext.Current.CancellationToken);
        Result<TeamMemberResponse> cleared = await _handler.HandleAsync(new UpdateTeamMemberCommand(_member.Id.Value, toNone), TestContext.Current.CancellationToken);

        moved.Value.TeamName.ShouldBe("Platform");
        cleared.Value.TeamId.ShouldBeNull();
        _member.TeamId.ShouldBeNull();
    }

    [Fact]
    public async Task Moving_a_member_to_a_full_team_fails_and_keeps_the_member_unchanged()
    {
        Team team = FullTeam();
        var request = new UpdateTeamMemberRequest("Rahul M.", 32m, [new SkillRequest("Azure", 3)], TeamId: team.Id.Value);

        Result<TeamMemberResponse> result = await _handler.HandleAsync(new UpdateTeamMemberCommand(_member.Id.Value, request), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().ShouldBe(ResourcePoolErrors.MemberTeamFull);
        _member.Name.ShouldBe("Rahul Mehta");
        _member.TeamId.ShouldBeNull();
        await _repository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_member_of_a_full_team_can_still_be_edited()
    {
        Team team = FullTeam();
        _member.AssignToTeam(team.Id);
        var request = new UpdateTeamMemberRequest("Rahul M.", 32m, [new SkillRequest("Azure", 3)], TeamId: team.Id.Value);

        Result<TeamMemberResponse> result = await _handler.HandleAsync(new UpdateTeamMemberCommand(_member.Id.Value, request), TestContext.Current.CancellationToken);

        result.Value.Name.ShouldBe("Rahul M.");
        result.Value.TeamId.ShouldBe(team.Id.Value);
    }

    private Team FullTeam()
    {
        Team team = Team.Create(MemberBuilder.Owner, TeamName.Create("Platform").Value);
        _teams.FindAsync(team.Id, Arg.Any<CancellationToken>()).Returns(team);
        _repository.CountByTeamAsync(team.Id, Arg.Any<CancellationToken>()).Returns(ResourcePoolLimits.MaxMembersPerTeam);
        return team;
    }

    [Fact]
    public async Task Updating_a_member_with_an_unknown_team_fails_and_keeps_the_member_unchanged()
    {
        Guid unknown = Guid.NewGuid();
        var request = new UpdateTeamMemberRequest("Rahul M.", 32m, [new SkillRequest("Azure", 3)], TeamId: unknown);

        Result<TeamMemberResponse> result = await _handler.HandleAsync(new UpdateTeamMemberCommand(_member.Id.Value, request), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().ShouldBe(ResourcePoolErrors.MemberTeamNotFound(unknown));
        _member.Name.ShouldBe("Rahul Mehta");
        await _repository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
