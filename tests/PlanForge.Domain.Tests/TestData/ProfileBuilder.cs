using PlanForge.Domain.ResourcePool;

namespace PlanForge.Domain.Tests.TestData;

/// <summary>Builds valid profiles for tests that are about something other than the profile rules.</summary>
internal static class ProfileBuilder
{
    public static TeamMemberProfile Valid(
        string name = "Rahul Mehta",
        decimal hours = 40m,
        params SkillEntry[] skills)
    {
        SkillEntry[] entries = skills.Length > 0 ? skills : [new SkillEntry("C#", 5)];
        return TeamMemberProfile.Create(name, hours, null, entries, TestPolicy.Standard, TestPolicy.Experience).Value;
    }

    /// <summary>A valid profile with a recorded total, for tests about years of experience.</summary>
    public static TeamMemberProfile WithYears(int? totalYears, params SkillEntry[] skills)
    {
        return TeamMemberProfile.Create(
            "Rahul Mehta", 40m, totalYears, skills, TestPolicy.Standard, TestPolicy.Experience).Value;
    }
}
