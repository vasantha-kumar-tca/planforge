using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Agents.Blueprint;

namespace ReqMapper.Agents.Tasks;

/// <summary>One skill a task may ask for.</summary>
/// <param name="SkillKey">The host's key for the skill.</param>
/// <param name="SkillDisplayName">The skill as a person reads it.</param>
internal sealed record VocabularyEntry(string SkillKey, string SkillDisplayName);

/// <summary>
/// The skills a task may name: those of the approved blueprint and those of the resource pool. A task that needs
/// a skill outside this list could never be matched to anyone, so the verifier rejects it. The model's skill name
/// is normalised by the host's normaliser, so spelling and case do not matter.
/// </summary>
internal sealed class SkillVocabulary
{
    private readonly PoolSkillIndex _pool;
    private readonly Dictionary<string, VocabularyEntry> _byKey = new(StringComparer.Ordinal);

    public SkillVocabulary(TechBlueprint blueprint, PoolSkillIndex pool)
    {
        ArgumentNullException.ThrowIfNull(blueprint);
        ArgumentNullException.ThrowIfNull(pool);

        _pool = pool;

        foreach (TechChoice choice in blueprint.Choices)
        {
            _byKey.TryAdd(choice.SkillKey, new VocabularyEntry(choice.SkillKey, choice.SkillName));
        }

        foreach (PoolSkillSummary skill in pool.Skills())
        {
            _byKey.TryAdd(skill.SkillKey, new VocabularyEntry(skill.SkillKey, skill.SkillDisplayName));
        }
    }

    /// <summary>Every allowed skill: blueprint skills first, then the pool's, each key once.</summary>
    public IReadOnlyList<VocabularyEntry> Entries => [.. _byKey.Values];

    /// <summary>Finds the allowed skill that <paramref name="skillName"/> names, or <see langword="null"/> when none does.</summary>
    public VocabularyEntry? Resolve(string skillName)
    {
        ArgumentNullException.ThrowIfNull(skillName);

        return _byKey.GetValueOrDefault(_pool.KeyOf(skillName));
    }
}
