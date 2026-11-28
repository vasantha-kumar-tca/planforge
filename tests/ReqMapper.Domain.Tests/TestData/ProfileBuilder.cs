using ReqMapper.Domain.ResourcePool;

namespace ReqMapper.Domain.Tests.TestData;

/// <summary>Builds valid profiles for tests that are about something other than the profile rules.</summary>
internal static class ProfileBuilder
{
    public static TeamMemberProfile Valid(
        string name = "Rahul Mehta",
        decimal hours = 40m,
        params SkillEntry[] skills)
    {
        SkillEntry[] entries = skills.Length > 0 ? skills : [new SkillEntry("C#", 5)];
        return TeamMemberProfile.Create(name, hours, entries, TestPolicy.Standard).Value;
    }
}
