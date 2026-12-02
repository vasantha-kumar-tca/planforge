using ReqMapper.Domain.ResourcePool;

namespace ReqMapper.Application.Helpers.SkillAliases;

/// <summary>The distinct skills of the pool, by key.</summary>
internal static class PoolSkillNames
{
    /// <summary>
    /// Every skill any member holds, keyed by <see cref="SkillName.Key"/>, with the display name to show:
    /// the ordinal-first spelling among the holders, so the choice never depends on member order.
    /// </summary>
    public static IReadOnlyDictionary<string, string> ByKey(IEnumerable<TeamMember> members) =>
        members
            .SelectMany(member => member.Skills)
            .GroupBy(skill => skill.Name.Key, skill => skill.Name.DisplayName, StringComparer.Ordinal)
            .ToDictionary(
                spellings => spellings.Key,
                spellings => spellings.Min(StringComparer.Ordinal) ?? spellings.Key,
                StringComparer.Ordinal);
}
