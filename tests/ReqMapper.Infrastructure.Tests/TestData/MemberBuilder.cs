using ReqMapper.Domain.Ownership;
using ReqMapper.Domain.ResourcePool;

namespace ReqMapper.Infrastructure.Tests.TestData;

/// <summary>Builds valid members through the domain factories.</summary>
internal static class MemberBuilder
{
    public static TeamMember Valid(
        UserId owner,
        string name = "Rahul Mehta",
        decimal hours = 40m,
        params SkillEntry[] skills)
    {
        SkillEntry[] entries = skills.Length > 0 ? skills : [new SkillEntry("C#", 5), new SkillEntry("Azure", 3)];
        return TeamMember.Create(owner, Profile(name, hours, entries));
    }

    public static TeamMemberProfile Profile(string name, decimal hours, params SkillEntry[] skills) =>
        TeamMemberProfile.Create(name, hours, skills, TestPolicy.Standard).Value;
}
