using System.Text.Json;
using PlanForge.Agents.Abstractions.Matching;

namespace PlanForge.Agents.Abstractions.Tests;

/// <summary>Saved plan versions and checkpoints were written before years existed; they must still load.</summary>
public sealed class MatchingContractJsonTests
{
    private static readonly JsonSerializerOptions _web = new(JsonSerializerDefaults.Web);

    [Fact]
    public void A_skill_level_saved_without_years_reads_back_with_null_years()
    {
        SkillLevel? level = JsonSerializer.Deserialize<SkillLevel>("""{"skillKey":"C#","proficiency":4}""", _web);

        level.ShouldNotBeNull().YearsOfExperience.ShouldBeNull();
        level.Proficiency.ShouldBe(4);
    }

    [Fact]
    public void A_member_availability_saved_without_years_reads_back_with_null_years()
    {
        const string Json = """{"memberId":{"value":"4f6f6a8e-3a1c-4d0e-9a53-1f1d7b2f2b11"},"skills":[{"skillKey":"C#","proficiency":4}],"weeklyCapacity":40,"leaveHours":0}""";

        MemberAvailability? member = JsonSerializer.Deserialize<MemberAvailability>(Json, _web);

        member.ShouldNotBeNull().YearsOfExperience.ShouldBeNull();
        member.Skills.ShouldHaveSingleItem().YearsOfExperience.ShouldBeNull();
    }

    [Fact]
    public void Years_survive_a_round_trip()
    {
        var member = new MemberAvailability(new MemberId(Guid.NewGuid()), [new SkillLevel("C#", 4, 5)], 40m, 0m, 8);

        MemberAvailability? back = JsonSerializer.Deserialize<MemberAvailability>(JsonSerializer.Serialize(member, _web), _web);

        back.ShouldNotBeNull().YearsOfExperience.ShouldBe(8);
        back.Skills.ShouldHaveSingleItem().YearsOfExperience.ShouldBe(5);
    }
}
