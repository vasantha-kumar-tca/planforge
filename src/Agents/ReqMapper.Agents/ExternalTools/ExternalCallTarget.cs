using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.AI;
using ReqMapper.Agents.Abstractions.Streaming;

namespace ReqMapper.Agents.ExternalTools;

/// <summary>
/// Builds the short text that shows what an external tool call is about (ADR 0047). A URL becomes its host and path, without
/// user info, port, query or fragment. Any other call shows its first string argument, cleaned of control and format
/// characters, with runs of white space collapsed. The text is cut to a maximum length with an ellipsis.
/// </summary>
internal static partial class ExternalCallTarget
{
    private const string Ellipsis = "…";

    /// <summary>
    /// Returns the target of a call, or <see langword="null"/> when none can be shown safely: for a refusal of a hidden character,
    /// a too long or an unsupported argument the arguments are not shown at all, and for a URL that is not allowed only its host is.
    /// </summary>
    /// <param name="arguments">The call's arguments.</param>
    /// <param name="refusal">Why the call was refused, or <see langword="null"/> when it was not.</param>
    /// <param name="maxLength">The most characters the target may have, the ellipsis included.</param>
    public static string? Build(AIFunctionArguments arguments, ExternalCallRefusal? refusal, int maxLength)
    {
        if (refusal is ExternalCallRefusal.HiddenCharacter or ExternalCallRefusal.ArgumentTooLong or ExternalCallRefusal.UnsupportedArgument)
        {
            return null;
        }

        List<string> strings = [.. arguments.Select(argument => ReadString(argument.Value)).OfType<string>()];
        string? target = refusal == ExternalCallRefusal.UrlNotAllowed
            ? strings.Select(text => ReadUrl(text)).FirstOrDefault(url => url is not null)?.Host
            : strings.Select(Describe).FirstOrDefault(text => text.Length > 0);

        return string.IsNullOrEmpty(target) ? null : Cut(target, maxLength);
    }

    private static string? ReadString(object? value) => value switch
    {
        string text => text,
        JsonElement { ValueKind: JsonValueKind.String } element => element.GetString(),
        _ => null,
    };

    private static string Describe(string text)
    {
        Uri? url = ReadUrl(text);

        return url is not { Scheme: "https" } ? WithoutUrlQueries(Clean(text)) : url.AbsolutePath == "/" ? url.Host : url.Host + url.AbsolutePath;
    }

    /// <summary>Cuts the query and fragment off every word of the phrase that looks like a URL, with or without a scheme, so a token in it is never shown. Any other word keeps its <c>?</c> or <c>#</c>.</summary>
    private static string WithoutUrlQueries(string phrase) =>
        string.Join(' ', phrase.Split(' ').Select(word => UrlLikeWord().IsMatch(word) ? word[..word.IndexOfAny(['?', '#'])] : word));

    private static Uri? ReadUrl(string text)
    {
        string candidate = text.Trim().Replace('\\', '/');
        if (candidate.StartsWith("//", StringComparison.Ordinal))
        {
            candidate = $"{Uri.UriSchemeHttps}:{candidate}";
        }

        return Uri.TryCreate(candidate, UriKind.Absolute, out Uri? url) && url.Host.Length > 0 ? url : null;
    }

    private static string Clean(string text)
    {
        StringBuilder visible = new(text.Length);
        foreach (char character in text)
        {
            if (!char.IsControl(character) && char.GetUnicodeCategory(character) != UnicodeCategory.Format)
            {
                visible.Append(character);
            }
        }

        return Whitespace().Replace(visible.ToString(), " ").Trim();
    }

    private static string Cut(string text, int maxLength) =>
        text.Length <= maxLength ? text : string.Concat(text.AsSpan(0, maxLength - Ellipsis.Length), Ellipsis);

    [GeneratedRegex(@"^(?:[a-z][a-z0-9+.-]*://)?[a-z0-9-]+(?:\.[a-z0-9-]+)*\.[a-z]{2,}(?::\d+)?(?:/[^?#]*)?[?#]", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 1000)]
    private static partial Regex UrlLikeWord();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Whitespace();
}
