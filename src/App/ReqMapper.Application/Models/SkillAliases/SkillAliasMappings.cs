using ReqMapper.Agents.Abstractions.Matching;
using ReqMapper.Domain.ResourcePool;
using ReqMapper.Domain.SkillAliases;

namespace ReqMapper.Application.Models.SkillAliases;

/// <summary>Maps alias groups and pool members to their response DTO and to the agents library's contracts.</summary>
internal static class SkillAliasMappings
{
    public static PoolMemberSkills ToAgentContract(this TeamMember member) =>
        new([.. member.Skills.Select(skill => new SkillLevel(skill.Name.Key, skill.Proficiency.Value))]);

    public static ConfirmedAliasGroup ToAgentContract(this SkillAliasGroup group) =>
        new(group.CanonicalName.Key, [.. group.AllNames.Select(name => name.Key)]);

    public static SkillAliasGroupResponse ToResponse(this SkillAliasGroup group) => new(
        group.Id.Value,
        group.CanonicalName.DisplayName,
        [.. group.Aliases.Select(alias => alias.DisplayName)],
        group.Status.ToString());

    /// <summary>A missing list becomes an empty one, so the domain reports "add at least one alias" instead of failing with a null reference.</summary>
    public static IReadOnlyList<string> OrEmpty(this IReadOnlyList<string>? aliases) => aliases ?? [];
}
