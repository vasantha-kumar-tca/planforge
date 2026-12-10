using ReqMapper.Domain.ResourcePool;
using ReqMapper.Domain.Results;

namespace ReqMapper.Infrastructure.Persistence.Seeding;

/// <summary>
/// The demo team. It is chosen for the demos of later days: "Rahul" for What-If, <c>C#</c>,
/// <c>ASP.NET Core</c> and <c>.NET</c> held by different people for skill aliases, no <c>Go</c>
/// for the mandated-technology gap, specialists and multi-skilled people for the allocator, and
/// three capacities other than 40 hours, and Arjun as an exact proficiency tie with Sofia on the
/// front-end skills, so only years of experience separate them. Every member also has years of experience, in total and
/// per skill, so the allocator tie-break (ADR 0058) has data to show.
/// </summary>
public static class SampleTeam
{
    private static readonly SampleMember[] _members =
    [
        new("Rahul Mehta", 40m, 12, [new("C#", 5, 10), new("ASP.NET Core", 5, 8), new("SQL Server", 4, 9), new("Angular", 3, 4), new("Azure", 3, 5)]),
        new("Sofia Rossi", 40m, 9, [new("Angular", 5, 7), new("TypeScript", 5, 7), new("RxJS", 4, 5), new("CSS", 4, 9)]),
        new("Daniel Okafor", 40m, 14, [new("Java", 5, 13), new("Spring Boot", 4, 9), new("PostgreSQL", 4, 10), new("Kafka", 3, 4)]),
        new("Mei Lin", 32m, 7, [new("Python", 5, 7), new("PostgreSQL", 3, 4), new("Docker", 3, 3), new("Machine Learning", 4, 5)]),
        new("Lukas Weber", 40m, 11, [new("Kubernetes", 5, 6), new("Docker", 5, 8), new("Terraform", 4, 5), new("Azure", 4, 7), new("GitHub Actions", 4, 4)]),
        new("Aisha Khan", 40m, 6, [new("React", 4, 5), new("TypeScript", 4, 5), new("Node.js", 4, 6), new("MongoDB", 3, 3), new("Angular", 2, 1)]),
        new("Tomás García", 24m, 8, [new("Test Automation", 5, 8), new("Playwright", 4, 3), new("Selenium", 4, 6), new("C#", 3, 4)]),
        new("Priya Nair", 40m, 7, [new(".NET", 4, 6), new("C#", 4, 6), new("Azure", 3, 3), new("SQL Server", 3, 5), new("Power BI", 3, 2)]),
        new("Emma Johansson", 36m, 10, [new("Business Analysis", 5, 10), new("Scrum", 4, 7), new("SQL", 3, 5), new("Power BI", 2, 3)]),
        new("Arjun Rao", 40m, 4, [new("Angular", 5, 3), new("TypeScript", 5, 3), new("RxJS", 4, 2), new("CSS", 4, 4)]),
    ];

    /// <summary>
    /// The profiles, built through the same factory as a member typed in by a user, so they obey
    /// the same rules.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// When a sample breaks a rule, for example because the configured maximum capacity is below 40 or the maximum years below 14.
    /// </exception>
    public static IReadOnlyList<TeamMemberProfile> CreateProfiles(
        WeeklyCapacityPolicy capacityPolicy, ExperiencePolicy experiencePolicy)
    {
        ArgumentNullException.ThrowIfNull(capacityPolicy);
        ArgumentNullException.ThrowIfNull(experiencePolicy);

        return [.. _members.Select(member => CreateProfile(member, capacityPolicy, experiencePolicy))];
    }

    private static TeamMemberProfile CreateProfile(
        SampleMember member, WeeklyCapacityPolicy capacityPolicy, ExperiencePolicy experiencePolicy)
    {
        Result<TeamMemberProfile> result = TeamMemberProfile.Create(
            member.Name, member.WeeklyHours, member.TotalYears, member.Skills, capacityPolicy, experiencePolicy);

        return result.IsSuccess
            ? result.Value
            : throw new InvalidOperationException(
                $"The sample team member '{member.Name}' is not valid: {string.Join(" ", result.Errors.Select(error => error.Message))}");
    }

    private sealed record SampleMember(string Name, decimal WeeklyHours, int TotalYears, SkillEntry[] Skills);
}
