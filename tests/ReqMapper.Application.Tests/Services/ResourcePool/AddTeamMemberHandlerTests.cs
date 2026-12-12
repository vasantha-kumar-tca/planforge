using ReqMapper.Application.Contracts.Repositories.ResourcePool;
using ReqMapper.Application.Contracts.Services.Ownership;
using ReqMapper.Application.Models.ResourcePool;
using ReqMapper.Application.Services.ResourcePool;
using ReqMapper.Application.Tests.TestData;
using ReqMapper.Domain.ResourcePool;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Tests.Services.ResourcePool;

public sealed class AddTeamMemberHandlerTests
{
    private readonly ITeamMemberRepository _repository = Substitute.For<ITeamMemberRepository>();
    private readonly ITeamRepository _teams = Substitute.For<ITeamRepository>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly AddTeamMemberHandler _handler;

    public AddTeamMemberHandlerTests()
    {
        _currentUser.Id.Returns(MemberBuilder.Owner);
        _handler = new AddTeamMemberHandler(_repository, _teams, _currentUser, TestPolicy.Standard, TestPolicy.Experience);
    }

    [Fact]
    public async Task Adding_a_member_without_capacity_uses_the_policy_default()
    {
        var request = new AddTeamMemberRequest("Rahul Mehta", null, [new SkillRequest("C#", 5)]);

        Result<TeamMemberResponse> result = await _handler.HandleAsync(request, TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        result.Value.WeeklyCapacityHours.ShouldBe(TestPolicy.DefaultHours);
    }

    [Fact]
    public async Task Adding_a_member_with_fractional_capacity_keeps_the_hours()
    {
        var request = new AddTeamMemberRequest("Rahul Mehta", 37.5m, [new SkillRequest("C#", 5)]);

        Result<TeamMemberResponse> result = await _handler.HandleAsync(request, TestContext.Current.CancellationToken);

        result.Value.WeeklyCapacityHours.ShouldBe(37.5m);
    }

    [Fact]
    public async Task Adding_a_member_returns_the_new_member_with_its_skills_in_order()
    {
        var request = new AddTeamMemberRequest(
            "  Rahul Mehta ", 40m, [new SkillRequest("C#", 5), new SkillRequest(" Azure ", 3)]);

        Result<TeamMemberResponse> result = await _handler.HandleAsync(request, TestContext.Current.CancellationToken);

        result.Value.Id.ShouldNotBe(Guid.Empty);
        result.Value.Name.ShouldBe("Rahul Mehta");
        result.Value.Skills.ShouldBe([new MemberSkillResponse("C#", 5, null), new MemberSkillResponse("Azure", 3, null)]);
    }

    [Fact]
    public async Task Adding_a_member_with_years_saves_and_returns_the_total_and_the_skill_years()
    {
        var request = new AddTeamMemberRequest(
            "Rahul Mehta", 40m, [new SkillRequest(".NET", 4, 5), new SkillRequest("SQL", 3)], YearsOfExperience: 8);

        Result<TeamMemberResponse> result = await _handler.HandleAsync(request, TestContext.Current.CancellationToken);

        result.Value.YearsOfExperience.ShouldBe(8);
        result.Value.Skills.ShouldBe([new MemberSkillResponse(".NET", 4, 5), new MemberSkillResponse("SQL", 3, null)]);
    }

    [Fact]
    public async Task Adding_a_member_without_years_keeps_them_not_recorded()
    {
        var request = new AddTeamMemberRequest("Rahul Mehta", 40m, [new SkillRequest("C#", 5)]);

        Result<TeamMemberResponse> result = await _handler.HandleAsync(request, TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        result.Value.YearsOfExperience.ShouldBeNull();
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(51)]
    public async Task Adding_a_member_with_total_years_outside_the_range_fails_at_the_total(int years)
    {
        var request = new AddTeamMemberRequest("Rahul Mehta", 40m, [new SkillRequest("C#", 5)], years);

        Result<TeamMemberResponse> result = await _handler.HandleAsync(request, TestContext.Current.CancellationToken);

        AssertFailedWith(result, "ResourcePool.YearsOfExperienceOutOfRange", "YearsOfExperience");
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(51)]
    public async Task Adding_a_member_with_skill_years_outside_the_range_fails_at_that_skill(int years)
    {
        var request = new AddTeamMemberRequest("Rahul Mehta", 40m, [new SkillRequest("C#", 5, years)]);

        Result<TeamMemberResponse> result = await _handler.HandleAsync(request, TestContext.Current.CancellationToken);

        AssertFailedWith(result, "ResourcePool.YearsOfExperienceOutOfRange", "Skills[0].YearsOfExperience");
    }

    [Fact]
    public async Task Adding_a_member_whose_skill_years_exceed_the_total_fails_at_that_skill()
    {
        var request = new AddTeamMemberRequest("Rahul Mehta", 40m, [new SkillRequest(".NET", 4, 9)], 8);

        Result<TeamMemberResponse> result = await _handler.HandleAsync(request, TestContext.Current.CancellationToken);

        AssertFailedWith(result, "ResourcePool.SkillYearsAboveTotal", "Skills[0].YearsOfExperience");
    }

    [Fact]
    public async Task Skill_years_above_the_total_are_reported_on_the_entered_row_after_an_invalid_row()
    {
        var request = new AddTeamMemberRequest("Rahul Mehta", 40m, [new SkillRequest("", 3), new SkillRequest(".NET", 4, 9)], 8);

        Result<TeamMemberResponse> result = await _handler.HandleAsync(request, TestContext.Current.CancellationToken);

        result.Errors.Select(error => error.Target).ShouldBe(["Skills[0].Name", "Skills[1].YearsOfExperience"]);
    }

    [Fact]
    public async Task Adding_a_member_stores_it_for_the_current_user_and_saves()
    {
        var request = new AddTeamMemberRequest("Rahul Mehta", 40m, [new SkillRequest("C#", 5)]);

        await _handler.HandleAsync(request, TestContext.Current.CancellationToken);

        _repository.Received(1).Add(Arg.Is<TeamMember>(member => member.OwnerId == MemberBuilder.Owner));
        await _repository.Received(1).SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Adding_a_member_whose_name_is_already_used_succeeds()
    {
        var request = new AddTeamMemberRequest("Rahul Mehta", 40m, [new SkillRequest("C#", 5)]);

        Result<TeamMemberResponse> first = await _handler.HandleAsync(request, TestContext.Current.CancellationToken);
        Result<TeamMemberResponse> second = await _handler.HandleAsync(request, TestContext.Current.CancellationToken);

        first.IsSuccess.ShouldBeTrue();
        second.IsSuccess.ShouldBeTrue();
        second.Value.Id.ShouldNotBe(first.Value.Id);
        _repository.Received(2).Add(Arg.Any<TeamMember>());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(61)]
    public async Task Adding_a_member_with_capacity_outside_the_policy_fails_and_saves_nothing(int hours)
    {
        var request = new AddTeamMemberRequest("Rahul Mehta", hours, [new SkillRequest("C#", 5)]);

        Result<TeamMemberResponse> result = await _handler.HandleAsync(request, TestContext.Current.CancellationToken);

        AssertFailedWith(result, "ResourcePool.WeeklyCapacityOutOfRange", "WeeklyCapacityHours");
    }

    [Fact]
    public async Task Adding_a_member_with_proficiency_out_of_range_fails_and_saves_nothing()
    {
        var request = new AddTeamMemberRequest("Rahul Mehta", 40m, [new SkillRequest("C#", 6)]);

        Result<TeamMemberResponse> result = await _handler.HandleAsync(request, TestContext.Current.CancellationToken);

        AssertFailedWith(result, "ResourcePool.ProficiencyOutOfRange", "Skills[0].Proficiency");
    }

    [Fact]
    public async Task Adding_a_member_without_a_name_fails_and_saves_nothing()
    {
        var request = new AddTeamMemberRequest(" ", 40m, [new SkillRequest("C#", 5)]);

        Result<TeamMemberResponse> result = await _handler.HandleAsync(request, TestContext.Current.CancellationToken);

        AssertFailedWith(result, "ResourcePool.NameRequired", "Name");
    }

    [Fact]
    public async Task Adding_a_member_without_skills_fails_and_saves_nothing()
    {
        var request = new AddTeamMemberRequest("Rahul Mehta", 40m, []);

        Result<TeamMemberResponse> result = await _handler.HandleAsync(request, TestContext.Current.CancellationToken);

        AssertFailedWith(result, "ResourcePool.SkillsRequired", "Skills");
    }

    [Fact]
    public async Task Adding_a_member_with_a_missing_skill_list_reports_that_a_skill_is_required()
    {
        var request = new AddTeamMemberRequest("Rahul Mehta", 40m, null!);

        Result<TeamMemberResponse> result = await _handler.HandleAsync(request, TestContext.Current.CancellationToken);

        AssertFailedWith(result, "ResourcePool.SkillsRequired", "Skills");
    }

    [Fact]
    public async Task Adding_a_member_with_the_same_skill_twice_fails_at_the_later_skill()
    {
        var request = new AddTeamMemberRequest(
            "Rahul Mehta", 40m, [new SkillRequest("C#", 4), new SkillRequest(" c# ", 3)]);

        Result<TeamMemberResponse> result = await _handler.HandleAsync(request, TestContext.Current.CancellationToken);

        AssertFailedWith(result, "ResourcePool.DuplicateSkill", "Skills[1].Name");
    }

    [Fact]
    public async Task Adding_a_member_with_several_broken_rules_reports_all_of_them()
    {
        var request = new AddTeamMemberRequest("", 0m, [new SkillRequest("C#", 9)]);

        Result<TeamMemberResponse> result = await _handler.HandleAsync(request, TestContext.Current.CancellationToken);

        result.Errors.Select(error => error.Target)
            .ShouldBe(["Name", "WeeklyCapacityHours", "Skills[0].Proficiency"], ignoreOrder: true);
    }

    private void AssertFailedWith(Result<TeamMemberResponse> result, string code, string target)
    {
        result.IsFailure.ShouldBeTrue();
        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Code.ShouldBe(code);
        error.Target.ShouldBe(target);
        error.Type.ShouldBe(ErrorType.Validation);
        _repository.DidNotReceiveWithAnyArgs().Add(default!);
        _repository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_member_added_with_a_team_is_in_that_team()
    {
        Team team = Team.Create(MemberBuilder.Owner, TeamName.Create("Platform").Value);
        _teams.FindAsync(team.Id, Arg.Any<CancellationToken>()).Returns(team);
        var request = new AddTeamMemberRequest("Rahul Mehta", null, [new SkillRequest("C#", 5)], TeamId: team.Id.Value);

        Result<TeamMemberResponse> result = await _handler.HandleAsync(request, TestContext.Current.CancellationToken);

        result.Value.TeamId.ShouldBe(team.Id.Value);
        result.Value.TeamName.ShouldBe("Platform");
    }

    [Fact]
    public async Task A_member_can_take_the_last_place_in_a_team()
    {
        Team team = TeamWithMembers(ResourcePoolLimits.MaxMembersPerTeam - 1);
        var request = new AddTeamMemberRequest("Rahul Mehta", null, [new SkillRequest("C#", 5)], TeamId: team.Id.Value);

        Result<TeamMemberResponse> result = await _handler.HandleAsync(request, TestContext.Current.CancellationToken);

        result.Value.TeamId.ShouldBe(team.Id.Value);
    }

    [Fact]
    public async Task Adding_a_member_to_a_full_team_fails_on_the_team_field_and_saves_nothing()
    {
        Team team = TeamWithMembers(ResourcePoolLimits.MaxMembersPerTeam);
        var request = new AddTeamMemberRequest("Rahul Mehta", null, [new SkillRequest("C#", 5)], TeamId: team.Id.Value);

        Result<TeamMemberResponse> result = await _handler.HandleAsync(request, TestContext.Current.CancellationToken);

        AssertFailedWith(result, "ResourcePool.TooManyTeamMembers", "TeamId");
    }

    private Team TeamWithMembers(int count)
    {
        Team team = Team.Create(MemberBuilder.Owner, TeamName.Create("Platform").Value);
        _teams.FindAsync(team.Id, Arg.Any<CancellationToken>()).Returns(team);
        _repository.CountByTeamAsync(team.Id, Arg.Any<CancellationToken>()).Returns(count);
        return team;
    }

    [Fact]
    public async Task A_member_added_without_a_team_has_no_team()
    {
        var request = new AddTeamMemberRequest("Rahul Mehta", null, [new SkillRequest("C#", 5)]);

        Result<TeamMemberResponse> result = await _handler.HandleAsync(request, TestContext.Current.CancellationToken);

        result.Value.TeamId.ShouldBeNull();
        result.Value.TeamName.ShouldBeNull();
    }

    [Fact]
    public async Task Adding_a_member_to_an_unknown_team_fails_on_the_team_field_and_saves_nothing()
    {
        Guid unknown = Guid.NewGuid();
        var request = new AddTeamMemberRequest("Rahul Mehta", null, [new SkillRequest("C#", 5)], TeamId: unknown);

        Result<TeamMemberResponse> result = await _handler.HandleAsync(request, TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().ShouldBe(ResourcePoolErrors.MemberTeamNotFound(unknown));
        _repository.DidNotReceive().Add(Arg.Any<TeamMember>());
        await _repository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
