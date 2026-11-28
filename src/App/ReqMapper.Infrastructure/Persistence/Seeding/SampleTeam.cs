using ReqMapper.Domain.ResourcePool;
using ReqMapper.Domain.Results;

namespace ReqMapper.Infrastructure.Persistence.Seeding;

/// <summary>
/// The demo team. It is chosen for the demos of later days: "Rahul" for What-If, <c>C#</c>,
/// <c>ASP.NET Core</c> and <c>.NET</c> held by different people for skill aliases, no <c>Go</c>
/// for the mandated-technology gap, specialists and multi-skilled people for the allocator, and
/// three capacities other than 40 hours.
/// </summary>
public static class SampleTeam
{
    private static readonly SampleMember[] _members =
    [
        new("Rahul Mehta", 40m, [new("C#", 5), new("ASP.NET Core", 5), new("SQL Server", 4), new("Angular", 3), new("Azure", 3)]),
        new("Sofia Rossi", 40m, [new("Angular", 5), new("TypeScript", 5), new("RxJS", 4), new("CSS", 4)]),
        new("Daniel Okafor", 40m, [new("Java", 5), new("Spring Boot", 4), new("PostgreSQL", 4), new("Kafka", 3)]),
        new("Mei Lin", 32m, [new("Python", 5), new("PostgreSQL", 3), new("Docker", 3), new("Machine Learning", 4)]),
        new("Lukas Weber", 40m, [new("Kubernetes", 5), new("Docker", 5), new("Terraform", 4), new("Azure", 4), new("GitHub Actions", 4)]),
        new("Aisha Khan", 40m, [new("React", 4), new("TypeScript", 4), new("Node.js", 4), new("MongoDB", 3), new("Angular", 2)]),
        new("Tomás García", 24m, [new("Test Automation", 5), new("Playwright", 4), new("Selenium", 4), new("C#", 3)]),
        new("Priya Nair", 40m, [new(".NET", 4), new("C#", 4), new("Azure", 3), new("SQL Server", 3), new("Power BI", 3)]),
        new("Emma Johansson", 36m, [new("Business Analysis", 5), new("Scrum", 4), new("SQL", 3), new("Power BI", 2)]),
    ];

    /// <summary>
    /// The profiles, built through the same factory as a member typed in by a user, so they obey
    /// the same rules.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// When a sample breaks a rule, for example because the configured maximum capacity is below 40.
    /// </exception>
    public static IReadOnlyList<TeamMemberProfile> CreateProfiles(WeeklyCapacityPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(policy);

        return [.. _members.Select(member => CreateProfile(member, policy))];
    }

    private static TeamMemberProfile CreateProfile(SampleMember member, WeeklyCapacityPolicy policy)
    {
        Result<TeamMemberProfile> result = TeamMemberProfile.Create(member.Name, member.WeeklyHours, member.Skills, policy);

        return result.IsSuccess
            ? result.Value
            : throw new InvalidOperationException(
                $"The sample team member '{member.Name}' is not valid: {string.Join(" ", result.Errors.Select(error => error.Message))}");
    }

    private sealed record SampleMember(string Name, decimal WeeklyHours, SkillEntry[] Skills);
}
