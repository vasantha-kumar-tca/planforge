using System.Text.RegularExpressions;
using ReqMapper.Agents.Allocation;

namespace ReqMapper.Agents.Agents;

/// <summary>
/// The one rule every review verifier applies to model-written text: not blank, within the length cap, and no number
/// except inside an id the verifier knows. The model never writes arithmetic; C# shows the numbers.
/// </summary>
internal static partial class ReviewTextRule
{
    /// <summary>True when <paramref name="text"/> passes the rule. Numbers are allowed only inside <paramref name="knownIds"/>.</summary>
    public static bool IsAcceptable(string? text, IReadOnlySet<string> knownIds)
    {
        ArgumentNullException.ThrowIfNull(knownIds);

        if (string.IsNullOrWhiteSpace(text) || text.Length > AllocationReviewLimits.MaxTextCharacters)
        {
            return false;
        }

        return WordPattern().Matches(WithoutHyphenatedIds(text, knownIds))
            .Select(match => match.Value.TrimEnd('.'))
            .Where(word => word.Any(char.IsDigit))
            .All(knownIds.Contains);
    }

    /// <summary>A hyphenated id, such as a member's GUID, would split into digit groups, so known ones are taken out first.</summary>
    private static string WithoutHyphenatedIds(string text, IReadOnlySet<string> knownIds) =>
        knownIds.Where(id => id.Contains('-', StringComparison.Ordinal)).Aggregate(text, (current, id) => current.Replace(id, " ", StringComparison.OrdinalIgnoreCase));

    [GeneratedRegex(@"[\p{L}\p{Nd}.]+")]
    private static partial Regex WordPattern();
}
