using System.Text.RegularExpressions;

namespace ReqMapper.Agents.ExternalTools;

/// <summary>
/// Finds the <c>https</c> URLs in a tool result. A tool result is free text or markdown from outside, so a pattern is the
/// right tool here; the model's own output is never read this way. Only URLs on an allowed host are returned.
/// </summary>
internal static partial class ExternalResultUrls
{
    private const string TrailingPunctuation = ".,;:!?\"'";

    public static IReadOnlyList<Uri> Find(string text, IReadOnlyList<string> allowedHosts)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(allowedHosts);

        List<Uri> found = [];
        HashSet<string> seen = new(StringComparer.Ordinal);

        foreach (Match match in UrlPattern().Matches(text))
        {
            string candidate = match.Value.TrimEnd(TrailingPunctuation.ToCharArray());
            if (Uri.TryCreate(candidate, UriKind.Absolute, out Uri? url)
                && url.Scheme == Uri.UriSchemeHttps
                && url.IsDefaultPort
                && url.UserInfo.Length == 0
                && allowedHosts.Any(host => string.Equals(host, url.Host, StringComparison.OrdinalIgnoreCase))
                && seen.Add(url.AbsoluteUri))
            {
                found.Add(url);
            }
        }

        return found;
    }

    [GeneratedRegex(@"https://[^\s""'<>()\[\]\\]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex UrlPattern();
}
