namespace PlanForge.Domain.ResourcePool;

/// <summary>
/// One skill of a team member, with how well the member knows it and, when recorded, for how
/// many years.
/// </summary>
public sealed record MemberSkill
{
    public MemberSkill(SkillName name, Proficiency proficiency, YearsOfExperience? yearsOfExperience = null)
    {
        Name = name;
        Proficiency = proficiency;
        YearsOfExperience = yearsOfExperience;
    }

    // EF Core cannot bind constructor parameters to owned references, so it needs this
    // constructor and then fills the properties. The values are never read before that.
    private MemberSkill()
    {
        Name = null!;
        Proficiency = null!;
    }

    public SkillName Name { get; }

    public Proficiency Proficiency { get; }

    /// <summary>Years in this skill; <c>null</c> when not recorded.</summary>
    public YearsOfExperience? YearsOfExperience { get; }
}
