using ReqMapper.Agents.Abstractions.Matching;

namespace ReqMapper.Agents.Matching;

/// <summary>
/// Decides whether a member holds a skill, treating the keys of a confirmed alias group as one skill
/// (ADR 0013). A member qualifies through the highest proficiency held among the group's keys. A key
/// in no group matches only itself.
/// </summary>
internal sealed class SkillMatcher
{
    private readonly Dictionary<string, HashSet<string>> _groupOfKey = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _canonicalOfKey = new(StringComparer.Ordinal);

    /// <exception cref="ArgumentException">Two groups share a skill key (a host bug).</exception>
    public SkillMatcher(IReadOnlyList<ConfirmedAliasGroup> confirmedGroups)
    {
        ArgumentNullException.ThrowIfNull(confirmedGroups);

        foreach (ConfirmedAliasGroup group in confirmedGroups)
        {
            Register(group);
        }
    }

    /// <summary>Whether <paramref name="member"/> holds <paramref name="skillKey"/> at <paramref name="minimumProficiency"/> or better.</summary>
    public bool Holds(PoolMemberSkills member, string skillKey, int minimumProficiency)
    {
        ArgumentNullException.ThrowIfNull(member);
        ArgumentNullException.ThrowIfNull(skillKey);

        HashSet<string> keys = KeysThatCountAs(skillKey);

        return member.Skills.Any(skill => keys.Contains(skill.SkillKey) && skill.Proficiency >= minimumProficiency);
    }

    /// <summary>How many of <paramref name="members"/> hold <paramref name="skillKey"/>.</summary>
    public int CountHolders(IReadOnlyList<PoolMemberSkills> members, string skillKey, int minimumProficiency)
    {
        ArgumentNullException.ThrowIfNull(members);

        return members.Count(member => Holds(member, skillKey, minimumProficiency));
    }

    /// <summary>The key that stands for the whole skill group of <paramref name="skillKey"/>: the canonical key of its confirmed alias group, or the key itself when it is in none.</summary>
    public string GroupKey(string skillKey)
    {
        ArgumentNullException.ThrowIfNull(skillKey);

        return _canonicalOfKey.GetValueOrDefault(skillKey, skillKey);
    }

    /// <summary>The best proficiency <paramref name="member"/> holds in <paramref name="skillKey"/> or one of its aliases, or 0 when they hold none.</summary>
    public int HeldProficiency(PoolMemberSkills member, string skillKey)
    {
        ArgumentNullException.ThrowIfNull(member);
        ArgumentNullException.ThrowIfNull(skillKey);

        HashSet<string> keys = KeysThatCountAs(skillKey);

        return member.Skills.Where(skill => keys.Contains(skill.SkillKey)).Select(skill => skill.Proficiency).DefaultIfEmpty(0).Max();
    }

    /// <summary>
    /// The years <paramref name="member"/> has in <paramref name="skillKey"/> or one of its aliases: among the entries at the best
    /// proficiency, the largest recorded years, or <c>null</c> when none of them has years. Taking the largest never shows the
    /// member as more junior than an entry says, and it does not depend on entry order.
    /// </summary>
    public int? HeldYears(PoolMemberSkills member, string skillKey)
    {
        ArgumentNullException.ThrowIfNull(member);
        ArgumentNullException.ThrowIfNull(skillKey);

        HashSet<string> keys = KeysThatCountAs(skillKey);
        List<SkillLevel> held = [.. member.Skills.Where(skill => keys.Contains(skill.SkillKey))];
        int best = held.Select(skill => skill.Proficiency).DefaultIfEmpty(0).Max();

        return held.Where(skill => skill.Proficiency == best).Max(skill => skill.YearsOfExperience);
    }

    private HashSet<string> KeysThatCountAs(string skillKey) =>
        _groupOfKey.TryGetValue(skillKey, out HashSet<string>? group) ? group : [skillKey];

    private void Register(ConfirmedAliasGroup group)
    {
        ArgumentNullException.ThrowIfNull(group);

        HashSet<string> keys = new(group.SkillKeys, StringComparer.Ordinal) { group.CanonicalKey };
        foreach (string key in keys)
        {
            if (!_groupOfKey.TryAdd(key, keys))
            {
                throw new ArgumentException($"The skill key '{key}' is in more than one confirmed alias group.", nameof(group));
            }

            _canonicalOfKey[key] = group.CanonicalKey;
        }
    }
}
