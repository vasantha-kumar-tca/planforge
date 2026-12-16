namespace PlanForge.Agents.Abstractions.Matching;

/// <summary>
/// Counts how many pool members hold each skill, treating the skills of a confirmed alias group as
/// one skill. The count is deterministic C# and never involves a model.
/// </summary>
public interface ISkillHolderCounter
{
    /// <summary>Counts the holders of each skill key in <paramref name="query"/>.</summary>
    /// <param name="query">The members, the confirmed groups and the skill keys to count.</param>
    /// <returns>One count per distinct requested key, in the order the keys were requested.</returns>
    /// <exception cref="ArgumentException">
    /// Two confirmed groups share a skill key. The host must pass non-overlapping groups.
    /// </exception>
    IReadOnlyList<SkillHolderCount> Count(SkillHolderQuery query);
}
