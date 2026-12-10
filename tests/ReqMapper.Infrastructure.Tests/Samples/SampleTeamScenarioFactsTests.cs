using ReqMapper.Domain.ResourcePool;
using ReqMapper.Infrastructure.Persistence.Seeding;
using ReqMapper.Infrastructure.Tests.TestData;

namespace ReqMapper.Infrastructure.Tests.Samples;

/// <summary>
/// What the sample scenarios (<c>samples/requirements/README.md</c>) assume about the seeded team. If a fact stops holding the
/// scenario no longer shows what its README says, so add a member to <see cref="SampleTeam"/> or change the sample.
/// </summary>
public sealed class SampleTeamScenarioFactsTests
{
    private readonly IReadOnlyList<TeamMemberProfile> _profiles = SampleTeam.CreateProfiles(TestPolicy.Standard, TestPolicy.Experience);

    [Fact]
    public void Nobody_on_the_team_holds_Go_so_the_payments_ledger_task_has_nobody()
    {
        HoldersOf("Go").ShouldBeEmpty();
    }

    [Fact]
    public void Only_Daniel_Okafor_holds_Kafka_so_the_event_stream_is_a_bus_factor()
    {
        HoldersOf("Kafka").ShouldBe(["Daniel Okafor"]);
    }

    [Fact]
    public void Only_Priya_Nair_holds_DotNet_so_the_portal_mandate_is_a_bus_factor()
    {
        HoldersOf(".NET").ShouldBe(["Priya Nair"]);
    }

    [Theory]
    [InlineData("Angular")]
    [InlineData("PostgreSQL")]
    [InlineData("Azure")]
    public void The_other_technologies_the_portal_mandates_have_two_or_more_holders(string skill)
    {
        HoldersOf(skill).Count.ShouldBeGreaterThanOrEqualTo(2);
    }

    [Fact]
    public void Arjun_Rao_ties_with_Sofia_Rossi_on_level_and_specialisation_but_has_fewer_Angular_years()
    {
        TeamMemberProfile sofia = Member("Sofia Rossi");
        TeamMemberProfile arjun = Member("Arjun Rao");

        arjun.WeeklyCapacity.ShouldBe(sofia.WeeklyCapacity);
        arjun.Skills.Select(entry => (entry.Name.Key, entry.Proficiency.Value))
            .ShouldBe(sofia.Skills.Select(entry => (entry.Name.Key, entry.Proficiency.Value)), ignoreOrder: true);
        arjun.Skills.Count.ShouldBe(sofia.Skills.Count);
        YearsIn(arjun, "Angular").ShouldBeLessThan(YearsIn(sofia, "Angular"));
    }

    private TeamMemberProfile Member(string name) => _profiles.Single(profile => profile.Name == name);

    private static int YearsIn(TeamMemberProfile profile, string skill) =>
        profile.Skills.Single(entry => entry.Name.Key == SkillName.ToKey(skill)).YearsOfExperience.ShouldNotBeNull().Value;

    private List<string> HoldersOf(string skill)
    {
        string key = SkillName.ToKey(skill);

        return [.. _profiles.Where(profile => profile.Skills.Any(entry => entry.Name.Key == key)).Select(profile => profile.Name)];
    }
}
