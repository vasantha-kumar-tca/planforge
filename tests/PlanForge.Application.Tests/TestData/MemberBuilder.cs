using PlanForge.Domain.Ownership;
using PlanForge.Domain.ResourcePool;

namespace PlanForge.Application.Tests.TestData;

/// <summary>Builds valid team members for tests that are about a use case, not the member rules.</summary>
internal static class MemberBuilder
{
    public static readonly UserId Owner = new(Guid.Parse("8b0f8f5e-2c4a-4f53-9d3e-6a1d2b7c9e01"));

    public static TeamMember Valid(string name = "Rahul Mehta", decimal hours = 40m, params SkillEntry[] skills)
    {
        SkillEntry[] entries = skills.Length > 0 ? skills : [new SkillEntry("C#", 5)];
        return Build(name, hours, null, entries);
    }

    /// <summary>A valid member with a recorded total, for tests about years of experience.</summary>
    public static TeamMember WithYears(int? totalYears, params SkillEntry[] skills) =>
        Build("Rahul Mehta", 40m, totalYears, skills);

    private static TeamMember Build(string name, decimal hours, int? totalYears, SkillEntry[] skills)
    {
        TeamMemberProfile profile = TeamMemberProfile.Create(
            name, hours, totalYears, skills, TestPolicy.Standard, TestPolicy.Experience).Value;
        return TeamMember.Create(Owner, profile);
    }
}
