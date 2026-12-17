using System.Text.RegularExpressions;
using PlanForge.Agents.Abstractions;

namespace PlanForge.Application.Helpers.ExternalTools;

/// <summary>Turns a technical agent or source name into the name people read: "MicrosoftLearn" becomes "Microsoft Learn".</summary>
public static partial class DisplayNameFormatter
{
    // Splitting PascalCase cannot produce an ampersand or keep an acronym ("AWS") whole, so these labels are the named exceptions.
    private static readonly Dictionary<string, string> _labels = new(StringComparer.Ordinal)
    {
        [AgentNames.GapRiskReviewer] = "Gap & Risk Reviewer",
        ["AwsKnowledge"] = "AWS Knowledge",
    };

    public static string Format(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        return _labels.TryGetValue(name, out string? label) ? label : WordBoundary().Replace(name, " ");
    }

    [GeneratedRegex("(?<=[a-z0-9])(?=[A-Z])")]
    private static partial Regex WordBoundary();
}
