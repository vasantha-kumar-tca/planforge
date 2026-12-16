using PlanForge.Domain.ResourcePool;

namespace PlanForge.Application.Models.ResourcePool;

/// <summary>Maps between the domain and the resource pool DTOs, in both directions.</summary>
internal static class ResourcePoolMappings
{
    public static TeamResponse ToResponse(this Team team, int memberCount) =>
        new(team.Id.Value, team.Name.DisplayName, memberCount);

    public static TeamMemberResponse ToResponse(this TeamMember member, string? teamName) => new(
        member.Id.Value,
        member.Name,
        member.WeeklyCapacity.Hours,
        member.YearsOfExperience?.Value,
        [.. member.Skills.Select(skill => new MemberSkillResponse(
            skill.Name.DisplayName, skill.Proficiency.Value, skill.YearsOfExperience?.Value))],
        member.TeamId?.Value,
        teamName);

    /// <summary>A missing list becomes an empty one, so the domain reports "add at least one skill" instead of failing with a null reference.</summary>
    public static IReadOnlyList<SkillEntry> ToEntries(this IReadOnlyList<SkillRequest>? skills) =>
        skills is null ? [] : [.. skills.Select(skill => new SkillEntry(skill.Name, skill.Proficiency, skill.YearsOfExperience))];
}
