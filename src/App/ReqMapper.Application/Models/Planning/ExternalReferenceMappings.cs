using ReqMapper.Agents.Abstractions.ExternalTools;

namespace ReqMapper.Application.Models.Planning;

/// <summary>Maps verified external references to what the client receives.</summary>
internal static class ExternalReferenceMappings
{
    public static IReadOnlyList<ExternalReferenceResponse> ToResponses(this IReadOnlyList<ExternalReference> references) =>
        [.. references.Select(reference => new ExternalReferenceResponse(reference.SourceName, reference.Title, reference.Url.AbsoluteUri))];
}
