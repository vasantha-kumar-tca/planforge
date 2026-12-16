using PlanForge.Agents.Abstractions.ExternalTools;
using PlanForge.Application.Helpers.ExternalTools;

namespace PlanForge.Application.Models.Planning;

/// <summary>Maps verified external references and tool usage to what the client receives.</summary>
internal static class ExternalReferenceMappings
{
    public static IReadOnlyList<ExternalReferenceResponse> ToResponses(this IReadOnlyList<ExternalReference> references) =>
        [.. references.Select(reference => new ExternalReferenceResponse(
            reference.SourceName, DisplayNameFormatter.Format(reference.SourceName), reference.Title, reference.Url.AbsoluteUri))];

    /// <summary>The distinct pages of a result, in the order they first appear. Two choices citing one page list it once.</summary>
    public static IReadOnlyList<ExternalReferenceResponse> Distinct(this IEnumerable<IReadOnlyList<ExternalReferenceResponse>> groups) =>
        [.. groups.SelectMany(group => group).DistinctBy(reference => reference.Url, StringComparer.Ordinal)];

    public static ExternalToolUsageResponse? ToResponse(this ExternalToolUsage? usage) =>
        usage is null
            ? null
            : new ExternalToolUsageResponse(
                usage.AgentName,
                DisplayNameFormatter.Format(usage.AgentName),
                [.. usage.Sources.Select(source => new ExternalSourceUsageResponse(
                    source.SourceName, DisplayNameFormatter.Format(source.SourceName), source.Calls, source.Refused, source.Failed, source.Unavailable))]);
}
