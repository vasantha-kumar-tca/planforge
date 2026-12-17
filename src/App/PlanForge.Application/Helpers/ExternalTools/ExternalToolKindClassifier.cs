using PlanForge.Application.Contracts.Models.Planning;

namespace PlanForge.Application.Helpers.ExternalTools;

/// <summary>Tells from a tool's name whether it searches or fetches a page, so the run panel can word the call.</summary>
public static class ExternalToolKindClassifier
{
    // A search tool ends in "_search" or "_search_documentation"; a page tool ends in "_fetch" or "_read_documentation".
    private static readonly string[] _searchSuffixes = ["_search", "_search_documentation"];
    private static readonly string[] _fetchSuffixes = ["_fetch", "_read_documentation"];

    public static ExternalToolKind Classify(string toolName)
    {
        ArgumentNullException.ThrowIfNull(toolName);

        if (EndsWithAny(toolName, _searchSuffixes))
        {
            return ExternalToolKind.Search;
        }

        return EndsWithAny(toolName, _fetchSuffixes) ? ExternalToolKind.Fetch : ExternalToolKind.Other;
    }

    private static bool EndsWithAny(string toolName, string[] suffixes) =>
        suffixes.Any(suffix => toolName.EndsWith(suffix, StringComparison.OrdinalIgnoreCase));
}
