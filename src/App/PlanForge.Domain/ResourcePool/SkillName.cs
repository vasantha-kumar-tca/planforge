using System.Text;
using PlanForge.Domain.Results;

namespace PlanForge.Domain.ResourcePool;

/// <summary>
/// The name of a skill, as typed (<see cref="DisplayName"/>) and as compared (<see cref="Key"/>).
/// Two names are the same skill when their keys are equal (ADR 0013). This type is the only place
/// the normalisation rule is written:
/// trim, collapse every run of whitespace to one space, Unicode NFC, upper-case (invariant).
/// Symbols are kept, so <c>C#</c> and <c>C</c> are different skills.
/// </summary>
public sealed record SkillName : IEquatable<SkillName>
{
    private SkillName(string displayName, string key)
    {
        DisplayName = displayName;
        Key = key;
    }

    /// <summary>The name with whitespace tidied and the casing the user typed.</summary>
    public string DisplayName { get; }

    /// <summary>The normalised text used to decide whether two names are the same skill.</summary>
    public string Key { get; }

    public static Result<SkillName> Create(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return Result.Failure<SkillName>(ResourcePoolErrors.SkillNameRequired);
        }

        string displayName = CollapseWhitespace(name);
        if (displayName.Length > ResourcePoolLimits.MaxSkillNameLength)
        {
            return Result.Failure<SkillName>(ResourcePoolErrors.SkillNameTooLong);
        }

        return Result.Success(new SkillName(displayName, ToKey(displayName)));
    }

    /// <summary>
    /// The comparison key of any text, by the normalisation rule above. It does no validation, so
    /// callers that hold arbitrary text (such as an LLM answer) can compare it with stored skills.
    /// </summary>
    public static string ToKey(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        return CollapseWhitespace(name).Normalize(NormalizationForm.FormC).ToUpperInvariant();
    }

    // Equality follows the key, not the typed text: "C#" and " c# " are one skill.
    public bool Equals(SkillName? other) =>
        other is not null && string.Equals(Key, other.Key, StringComparison.Ordinal);

    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Key);

    private static string CollapseWhitespace(string name) =>
        string.Join(' ', name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
