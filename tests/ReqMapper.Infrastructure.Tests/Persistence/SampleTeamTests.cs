using ReqMapper.Domain.ResourcePool;
using ReqMapper.Infrastructure.Persistence.Seeding;
using ReqMapper.Infrastructure.Tests.TestData;

namespace ReqMapper.Infrastructure.Tests.Persistence;

public sealed class SampleTeamTests
{
    [Fact]
    public void The_sample_team_has_between_eight_and_ten_members()
    {
        IReadOnlyList<TeamMemberProfile> profiles = SampleTeam.CreateProfiles(TestPolicy.Standard, TestPolicy.Experience);

        profiles.Count.ShouldBeInRange(8, 10);
    }

    [Fact]
    public void Every_sample_member_has_at_least_two_skills()
    {
        IReadOnlyList<TeamMemberProfile> profiles = SampleTeam.CreateProfiles(TestPolicy.Standard, TestPolicy.Experience);

        profiles.ShouldAllBe(profile => profile.Skills.Count >= 2);
    }

    [Fact]
    public void The_sample_team_includes_Rahul_and_has_no_Go_developer()
    {
        IReadOnlyList<TeamMemberProfile> profiles = SampleTeam.CreateProfiles(TestPolicy.Standard, TestPolicy.Experience);

        profiles.Select(profile => profile.Name).ShouldContain("Rahul Mehta");
        profiles.SelectMany(profile => profile.Skills).ShouldNotContain(skill => skill.Name.Key == "GO");
    }

    [Fact]
    public void Three_sample_members_work_other_than_forty_hours()
    {
        IReadOnlyList<TeamMemberProfile> profiles = SampleTeam.CreateProfiles(TestPolicy.Standard, TestPolicy.Experience);

        profiles.Count(profile => profile.WeeklyCapacity.Hours != 40m).ShouldBe(3);
    }

    [Fact]
    public void C_sharp_ASP_NET_Core_and_dot_NET_are_held_by_different_people()
    {
        IReadOnlyList<TeamMemberProfile> profiles = SampleTeam.CreateProfiles(TestPolicy.Standard, TestPolicy.Experience);

        string[] aliasDemoKeys = ["ASP.NET CORE", ".NET"];
        foreach (string key in aliasDemoKeys)
        {
            profiles.Count(profile => profile.Skills.Any(skill => skill.Name.Key == key)).ShouldBe(1);
        }
    }

    [Fact]
    public void Every_sample_member_has_total_years_and_years_in_every_skill()
    {
        IReadOnlyList<TeamMemberProfile> profiles = SampleTeam.CreateProfiles(TestPolicy.Standard, TestPolicy.Experience);

        profiles.ShouldAllBe(profile => profile.YearsOfExperience != null
            && profile.Skills.All(skill => skill.YearsOfExperience != null));
    }

    [Fact]
    public void Creating_the_team_fails_clearly_when_the_years_maximum_is_below_a_sample_value()
    {
        InvalidOperationException error = Should.Throw<InvalidOperationException>(
            () => SampleTeam.CreateProfiles(TestPolicy.Standard, new ExperiencePolicy(5)));

        error.Message.ShouldContain("Years of experience must be a whole number from 0 to 5.");
    }

    [Fact]
    public void Creating_the_team_fails_clearly_when_the_policy_maximum_is_below_a_sample_capacity()
    {
        var strictPolicy = new WeeklyCapacityPolicy(defaultHours: 20m, maximumHours: 30m);

        InvalidOperationException error = Should.Throw<InvalidOperationException>(() => SampleTeam.CreateProfiles(strictPolicy, TestPolicy.Experience));

        error.Message.ShouldContain("Rahul Mehta");
    }
}
