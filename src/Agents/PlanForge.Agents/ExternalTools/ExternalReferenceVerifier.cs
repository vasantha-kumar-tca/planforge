using PlanForge.Agents.Abstractions.ExternalTools;

namespace PlanForge.Agents.ExternalTools;

/// <summary>
/// Keeps a cited page only when a successful external tool call of the same agent step returned its URL (ADR 0015).
/// The model cites, C# checks: a citation that no tool returned is dropped, and dropping it never drops the choice or
/// narrative it belongs to. A URL matches when the scheme is <c>https</c>, the host is equal ignoring case, and path and
/// query are equal exactly; the fragment is ignored.
/// </summary>
internal static class ExternalReferenceVerifier
{
    /// <summary>The most references one blueprint choice keeps.</summary>
    public const int MaxPerChoice = 3;

    /// <summary>The most references one risk narrative keeps.</summary>
    public const int MaxPerNarrative = 2;

    /// <summary>The longest title kept; a longer one is cut.</summary>
    public const int MaxTitleCharacters = 120;

    public static IReadOnlyList<ExternalReference> Verify(
        IReadOnlyList<ProposedExternalReference> proposed, IReadOnlyList<ExternalToolCallRecord> calls, int maxReferences)
    {
        ArgumentNullException.ThrowIfNull(proposed);
        ArgumentNullException.ThrowIfNull(calls);

        Dictionary<string, (string SourceName, Uri Url)> returned = ReturnedUrls(calls);
        HashSet<string> kept = new(StringComparer.Ordinal);
        List<ExternalReference> references = [];

        foreach (ProposedExternalReference reference in proposed)
        {
            if (references.Count >= maxReferences)
            {
                break;
            }

            if (reference is not null
                && Uri.TryCreate(reference.Url?.Trim(), UriKind.Absolute, out Uri? cited)
                && returned.TryGetValue(KeyOf(cited), out (string SourceName, Uri Url) match)
                && kept.Add(KeyOf(cited)))
            {
                references.Add(new ExternalReference(match.SourceName, TitleOf(reference.Title, match.Url), match.Url));
            }
        }

        return references;
    }

    private static Dictionary<string, (string SourceName, Uri Url)> ReturnedUrls(IReadOnlyList<ExternalToolCallRecord> calls)
    {
        Dictionary<string, (string SourceName, Uri Url)> returned = new(StringComparer.Ordinal);

        foreach (ExternalToolCallRecord call in calls.Where(call => call.Outcome == ExternalCallOutcome.Succeeded))
        {
            foreach (Uri url in call.ResultUrls)
            {
                returned.TryAdd(KeyOf(url), (call.SourceName, url));
            }
        }

        return returned;
    }

    /// <summary>The comparison key: <c>https</c> only (anything else gets a key no result has), host in lower case, path and query as written.</summary>
    private static string KeyOf(Uri url) =>
        url.Scheme == Uri.UriSchemeHttps ? $"{url.Scheme}://{url.Authority.ToLowerInvariant()}{url.PathAndQuery}" : $"unsupported:{url.OriginalString}";

    private static string TitleOf(string? title, Uri url)
    {
        string trimmed = title?.Trim() ?? string.Empty;

        return trimmed.Length == 0 ? url.AbsoluteUri : trimmed[..Math.Min(trimmed.Length, MaxTitleCharacters)];
    }
}
