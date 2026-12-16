namespace PlanForge.Agents.Abstractions.Matching;

/// <summary>
/// A port the host implements: turns a skill name as typed into the comparison key the library
/// uses to decide whether two names are the same skill.
/// </summary>
/// <remarks>
/// The host owns the normalisation rule so the keys it stores, the keys it sends to
/// <see cref="ISkillHolderCounter"/> and the keys the library derives from a model's answer always
/// agree. The rule must be deterministic and idempotent: normalising a key returns the key.
/// </remarks>
public interface ISkillNameNormaliser
{
    /// <summary>Returns the comparison key of <paramref name="skillName"/>.</summary>
    /// <param name="skillName">A skill name, as typed. It is never <see langword="null"/>.</param>
    /// <returns>The normalised key; equal keys mean the same skill.</returns>
    string ToKey(string skillName);
}
