using ReqMapper.Application.Models.ResourcePool;
using ReqMapper.Application.Services.ResourcePool;
using ReqMapper.Application.Tests.TestData;
using ReqMapper.Domain.ResourcePool;

namespace ReqMapper.Application.Tests.Services.ResourcePool;

public sealed class GetTeamMemberRulesHandlerTests
{
    private readonly GetTeamMemberRulesHandler _handler = new(TestPolicy.Standard, TestPolicy.Experience);

    [Fact]
    public void The_rules_report_the_default_and_maximum_weekly_hours_of_the_policy()
    {
        TeamMemberRulesResponse rules = _handler.Handle();

        rules.DefaultWeeklyCapacityHours.ShouldBe(40m);
        rules.MaximumWeeklyCapacityHours.ShouldBe(60m);
    }

    [Fact]
    public void The_rules_report_the_proficiency_scale_of_the_domain()
    {
        TeamMemberRulesResponse rules = _handler.Handle();

        rules.MinimumProficiency.ShouldBe(Proficiency.Minimum);
        rules.MaximumProficiency.ShouldBe(Proficiency.Maximum);
    }

    [Fact]
    public void The_rules_report_the_years_range_from_zero_to_the_policy_maximum()
    {
        TeamMemberRulesResponse rules = _handler.Handle();

        rules.MinimumYearsOfExperience.ShouldBe(0);
        rules.MaximumYearsOfExperience.ShouldBe(50);
    }
}
