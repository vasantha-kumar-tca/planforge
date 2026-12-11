using System.Text;
using ReqMapper.Domain.Results;

namespace ReqMapper.Domain.ResourcePool;

/// <summary>
/// The name of a team, as typed (<see cref="DisplayName"/>) and as compared (<see cref="Key"/>).
/// Two names are the same team name when their keys are equal, so "Payments" and " payments "
/// clash. The key rule is the one of <see cref="SkillName"/>: trim, collapse whitespace, Unicode NFC,
/// upper-case (invariant).
/// </summary>
public sealed record TeamName : IEquatable<TeamName>
{
    private TeamName(string displayName, string key)
    {
        DisplayName = displayName;
        Key = key;
    }

    /// <summary>The name with whitespace tidied and the casing the user typed.</summary>
    public string DisplayName { get; }

    /// <summary>The normalised text used to decide whether two names are the same.</summary>
    public string Key { get; }

    public static Result<TeamName> Create(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return Result.Failure<TeamName>(ResourcePoolErrors.TeamNameRequired);
        }

        string displayName = string.Join(' ', name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        // Normalising and upper-casing can lengthen the text (for example "ß" becomes "SS"), and the key has a column of the same size.
        string key = displayName.Normalize(NormalizationForm.FormC).ToUpperInvariant();
        if (displayName.Length > ResourcePoolLimits.MaxTeamNameLength || key.Length > ResourcePoolLimits.MaxTeamNameLength)
        {
            return Result.Failure<TeamName>(ResourcePoolErrors.TeamNameTooLong);
        }

        return Result.Success(new TeamName(displayName, key));
    }

    // Equality follows the key, not the typed text.
    public bool Equals(TeamName? other) =>
        other is not null && string.Equals(Key, other.Key, StringComparison.Ordinal);

    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Key);
}
