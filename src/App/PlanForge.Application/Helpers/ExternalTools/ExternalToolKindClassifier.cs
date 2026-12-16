using PlanForge.Application.Contracts.Models.Planning;

namespace PlanForge.Application.Helpers.ExternalTools;

/// <summary>Tells from a tool's name whether it searches or fetches a page, so the run panel can word the call.</summary>
public static class ExternalToolKindClassifier
{
    private const string SearchSuffix = "_search";
    private const string FetchSuffix = "_fetch";

    public static ExternalToolKind Classify(string toolName)
    {
        ArgumentNullException.ThrowIfNull(toolName);

        if (toolName.EndsWith(SearchSuffix, StringComparison.OrdinalIgnoreCase))
        {
            return ExternalToolKind.Search;
        }

        return toolName.EndsWith(FetchSuffix, StringComparison.OrdinalIgnoreCase) ? ExternalToolKind.Fetch : ExternalToolKind.Other;
    }
}
