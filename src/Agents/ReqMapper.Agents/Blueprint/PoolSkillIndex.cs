using System.Text.RegularExpressions;
using ReqMapper.Agents.Abstractions.Matching;
using ReqMapper.Agents.Matching;

namespace ReqMapper.Agents.Blueprint;

/// <summary>One skill of the pool and how many members hold it.</summary>
/// <param name="SkillKey">The host's key for the skill.</param>
/// <param name="SkillDisplayName">The name as the team wrote it.</param>
/// <param name="HolderCount">The members who hold it at any proficiency, counting confirmed aliases as one skill.</param>
internal sealed record PoolSkillSummary(string SkillKey, string SkillDisplayName, int HolderCount);

/// <summary>
/// Answers "who in the pool holds this skill" for one planning step: one snapshot of the pool, the confirmed alias
/// groups and the host's normaliser behind one object. It is the single source of every pool count in a blueprint,
/// shared by the tools the model may call and by the verifier that re-checks it.
/// </summary>
internal sealed class PoolSkillIndex
{
    /// <summary>A member holds a skill when the proficiency is at least this; any skill the pool lists counts.</summary>
    public const int AnyProficiency = 1;

    /// <summary>A separator between two skill names in one written name, in the form the normaliser keeps.</summary>
    private static readonly Regex _compoundSeparator = new(
        @"\s*(?:/|&|,)\s*|\s+\+\s+|\s+AND\s+",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private readonly PoolSkillSnapshot _snapshot;
    private readonly ISkillNameNormaliser _normaliser;
    private readonly SkillMatcher _matcher;
    private readonly SkillMatcher _exactMatcher = new([]);

    public PoolSkillIndex(PoolSkillSnapshot snapshot, IReadOnlyList<ConfirmedAliasGroup> confirmedGroups, ISkillNameNormaliser normaliser,
        BlueprintStrategy strategy = BlueprintStrategy.PreferPoolSkills)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(confirmedGroups);
        ArgumentNullException.ThrowIfNull(normaliser);

        _snapshot = snapshot;
        _normaliser = normaliser;
        _matcher = new SkillMatcher(confirmedGroups);
        Strategy = strategy;
    }

    /// <summary>How the run treats the pool's skills; it decides whether a choice may be tagged pool-aligned.</summary>
    public BlueprintStrategy Strategy { get; }

    /// <summary>The host's key for a skill name the model or the user wrote.</summary>
    public string KeyOf(string skillName)
    {
        ArgumentNullException.ThrowIfNull(skillName);

        return _normaliser.ToKey(skillName);
    }

    /// <summary>How many members hold <paramref name="skillKey"/> at <paramref name="minimumProficiency"/> or better.</summary>
    public int CountHolders(string skillKey, int minimumProficiency = AnyProficiency) =>
        _matcher.CountHolders(_snapshot.Members, skillKey, minimumProficiency);

    /// <summary>Whether a confirmed alias adds holders that the exact key alone would not find.</summary>
    public bool MatchedThroughAlias(string skillKey, int minimumProficiency = AnyProficiency) =>
        CountHolders(skillKey, minimumProficiency) > _exactMatcher.CountHolders(_snapshot.Members, skillKey, minimumProficiency);

    /// <summary>Every distinct skill of the pool with its holder count, in the order the snapshot lists them.</summary>
    public IReadOnlyList<PoolSkillSummary> Skills() =>
    [
        .. _snapshot.SkillNames
            .DistinctBy(name => name.SkillKey, StringComparer.Ordinal)
            .Select(name => new PoolSkillSummary(name.SkillKey, name.DisplayName, CountHolders(name.SkillKey))),
    ];

    /// <summary>The pool's skill names, most held first and then alphabetically, at most <paramref name="max"/> of them.</summary>
    public string[] MostHeldSkillNames(int max) =>
    [
        .. Skills()
            .OrderByDescending(skill => skill.HolderCount)
            .ThenBy(skill => skill.SkillDisplayName, StringComparer.OrdinalIgnoreCase)
            .Take(max)
            .Select(skill => skill.SkillDisplayName),
    ];

    /// <summary>
    /// The pool skills that <paramref name="skillKey"/> joins with a separator, such as
    /// <c>C# / ASP.NET Core</c>; empty when it names fewer than two pool skills. Used to keep a blueprint from
    /// inventing a name that could never match: a task must ask for one skill, not two at once (ADR 0013).
    /// </summary>
    public IReadOnlyList<PoolSkillName> JoinedPoolSkills(string skillKey)
    {
        ArgumentNullException.ThrowIfNull(skillKey);

        Dictionary<string, PoolSkillName> byKey = _snapshot.SkillNames
            .DistinctBy(name => name.SkillKey, StringComparer.Ordinal)
            .ToDictionary(name => name.SkillKey, StringComparer.Ordinal);

        return
        [
            .. _compoundSeparator.Split(skillKey)
                .Select(part => _normaliser.ToKey(part))
                .Where(part => part.Length > 0)
                .Distinct(StringComparer.Ordinal)
                .Select(part => byKey.GetValueOrDefault(part))
                .OfType<PoolSkillName>(),
        ];
    }
}
