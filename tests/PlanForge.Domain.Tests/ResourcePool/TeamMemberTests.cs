using PlanForge.Domain.Ownership;
using PlanForge.Domain.ResourcePool;
using PlanForge.Domain.Tests.TestData;

namespace PlanForge.Domain.Tests.ResourcePool;

public sealed class TeamMemberTests
{
    private static readonly UserId _owner = new(Guid.Parse("8b0f8f5e-2c4a-4f53-9d3e-6a1d2b7c9e01"));

    [Fact]
    public void A_new_member_carries_the_owner_and_the_profile_values()
    {
        TeamMemberProfile profile = ProfileBuilder.Valid(
            "Rahul Mehta", 37.5m, new SkillEntry("C#", 5), new SkillEntry("Azure", 3));

        TeamMember member = TeamMember.Create(_owner, profile);

        member.OwnerId.ShouldBe(_owner);
        member.Id.Value.ShouldNotBe(Guid.Empty);
        member.Name.ShouldBe("Rahul Mehta");
        member.WeeklyCapacity.Hours.ShouldBe(37.5m);
        member.Skills.Select(skill => skill.Name.DisplayName).ShouldBe(["C#", "Azure"]);
    }

    [Fact]
    public void A_member_without_an_owner_is_a_programmer_error()
    {
        Should.Throw<ArgumentException>(() => TeamMember.Create(default, ProfileBuilder.Valid()));
    }

    [Fact]
    public void Update_keeps_the_owner_and_the_id()
    {
        TeamMember member = TeamMember.Create(_owner, ProfileBuilder.Valid());
        MemberId id = member.Id;

        member.Update(ProfileBuilder.Valid("Someone Else", 20m));

        member.OwnerId.ShouldBe(_owner);
        member.Id.ShouldBe(id);
    }

    [Fact]
    public void Update_replaces_name_capacity_and_skills_in_the_given_order()
    {
        TeamMember member = TeamMember.Create(
            _owner, ProfileBuilder.Valid("Old Name", 40m, new SkillEntry("C#", 5), new SkillEntry("SQL", 3)));

        member.Update(ProfileBuilder.Valid("New Name", 24m, new SkillEntry("Go", 2), new SkillEntry("Angular", 4), new SkillEntry("Azure", 1)));

        member.Name.ShouldBe("New Name");
        member.WeeklyCapacity.Hours.ShouldBe(24m);
        member.Skills.Select(skill => skill.Name.DisplayName).ShouldBe(["Go", "Angular", "Azure"]);
        member.Skills.Select(skill => skill.Proficiency.Value).ShouldBe([2, 4, 1]);
    }

    [Fact]
    public void A_new_member_carries_the_recorded_years()
    {
        TeamMember member = TeamMember.Create(_owner, ProfileBuilder.WithYears(8, new SkillEntry(".NET", 4, 5)));

        member.YearsOfExperience.ShouldNotBeNull().Value.ShouldBe(8);
        member.Skills[0].YearsOfExperience.ShouldNotBeNull().Value.ShouldBe(5);
    }

    [Fact]
    public void Update_with_a_profile_without_years_clears_them()
    {
        TeamMember member = TeamMember.Create(_owner, ProfileBuilder.WithYears(8, new SkillEntry(".NET", 4, 5)));

        member.Update(ProfileBuilder.WithYears(null, new SkillEntry(".NET", 4)));

        member.YearsOfExperience.ShouldBeNull();
        member.Skills[0].YearsOfExperience.ShouldBeNull();
    }
}
