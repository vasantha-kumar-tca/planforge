using ReqMapper.Domain.Planning;
using ReqMapper.Domain.ResourcePool;
using ReqMapper.Domain.Results;

namespace ReqMapper.Domain.Tests.Planning;

public sealed class PlanningScopeTests
{
    [Fact]
    public void The_entire_pool_scope_has_no_teams_and_no_members()
    {
        PlanningScope scope = PlanningScope.EntirePool;

        scope.Mode.ShouldBe(PlanningScopeMode.EntirePool);
        scope.TeamIds.ShouldBeEmpty();
        scope.TeamNames.ShouldBeEmpty();
        scope.MemberIds.ShouldBeEmpty();
    }

    [Fact]
    public void The_best_technology_scope_has_no_teams_and_no_members()
    {
        PlanningScope scope = PlanningScope.BestTechnology;

        scope.Mode.ShouldBe(PlanningScopeMode.BestTechnology);
        scope.TeamIds.ShouldBeEmpty();
        scope.MemberIds.ShouldBeEmpty();
    }

    [Fact]
    public void A_team_scope_keeps_the_teams_names_and_members()
    {
        TeamId team = TeamId.New();
        MemberId member = MemberId.New();

        Result<PlanningScope> result = PlanningScope.ForTeams([team], ["Payments"], [member]);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Mode.ShouldBe(PlanningScopeMode.Teams);
        result.Value.TeamIds.ShouldBe([team]);
        result.Value.TeamNames.ShouldBe(["Payments"]);
        result.Value.MemberIds.ShouldBe([member]);
    }

    [Fact]
    public void A_team_scope_without_members_is_unprocessable_and_names_the_team()
    {
        Result<PlanningScope> result = PlanningScope.ForTeams([TeamId.New()], ["Payments"], []);

        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Code.ShouldBe("Planning.ScopeHasNoMembers");
        error.Type.ShouldBe(ErrorType.Unprocessable);
        error.Message.ShouldContain("Payments");
    }

    [Fact]
    public void A_team_scope_without_teams_is_a_programmer_error()
    {
        Should.Throw<ArgumentException>(() => PlanningScope.ForTeams([], [], [MemberId.New()]));
    }

    [Fact]
    public void A_team_scope_needs_one_name_per_team()
    {
        Should.Throw<ArgumentException>(() => PlanningScope.ForTeams([TeamId.New()], [], [MemberId.New()]));
    }
}
