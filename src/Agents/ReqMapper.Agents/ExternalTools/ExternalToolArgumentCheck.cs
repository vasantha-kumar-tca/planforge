using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.AI;
using ReqMapper.Agents.Abstractions.Streaming;

namespace ReqMapper.Agents.ExternalTools;

/// <summary>
/// Checks the arguments of an external tool call before the server sees them: their total size, and that every URL in them is
/// <c>https</c> and on an allowed host, and that no string hides characters. It reads every string argument, also inside objects and lists.
/// </summary>
internal static partial class ExternalToolArgumentCheck
{
    private const char NoBreakSpace = ' ';

    /// <summary>Returns why the call must be refused, with its category, or <see langword="null"/> when the arguments are acceptable.</summary>
    public static ArgumentProblem? FindProblem(AIFunctionArguments arguments, IReadOnlyList<string> allowedHosts, int maxCharacters)
    {
        List<string> strings = [];
        foreach (KeyValuePair<string, object?> argument in arguments)
        {
            if (!TryCollect(argument.Value, strings))
            {
                return new ArgumentProblem(ExternalCallRefusal.UnsupportedArgument, "An argument has a type that cannot be checked.");
            }
        }

        if (strings.Sum(text => text.Length) > maxCharacters)
        {
            return new ArgumentProblem(ExternalCallRefusal.ArgumentTooLong, $"The arguments are longer than {maxCharacters} characters.");
        }

        foreach (string text in strings)
        {
            ArgumentProblem? problem = FindStringProblem(text, allowedHosts);
            if (problem is not null)
            {
                return problem;
            }
        }

        return null;
    }

    /// <summary>
    /// Fails closed. A string with a tab, CR, LF, no-break space or any other control, format (zero-width, byte order mark)
    /// or line/paragraph separator character is refused outright, so nothing invisible can split or hide a link; this runs
    /// first, on every string. Then backslashes count as slashes and every link marker is checked on its own, also when it
    /// sits inside another candidate. A marker is a scheme followed by <c>:/</c>, a scheme of <c>http</c>, <c>https</c>,
    /// <c>ws</c>, <c>wss</c>, <c>ftp</c> or <c>file</c> followed by <c>:</c> alone, or <c>//</c>; any case. Each marker must
    /// start a candidate (the marker plus the run of non-whitespace characters after it) that parses cleanly as an absolute
    /// https URL on an allowed host, without credentials or a port; any odd character makes it fail to parse and the whole
    /// argument is refused. A marker without a scheme is read as https. Side effect, accepted: free text with <c>//</c> or
    /// <c>x:/</c> (for example <c>C:/temp</c>), <c>http:</c> and the like, is refused, and so is a <c>//</c> inside a URL
    /// path, and so is a multi-line phrase. Text without a marker, such as <c>asp.net: core</c>, passes.
    /// </summary>
    private static ArgumentProblem? FindStringProblem(string text, IReadOnlyList<string> allowedHosts)
    {
        return text.Any(IsHiddenCharacter)
            ? new ArgumentProblem(ExternalCallRefusal.HiddenCharacter, "An argument contains a hidden or line-break character.")
            : FindMarkerProblem(text, allowedHosts);
    }

    private static bool IsHiddenCharacter(char character) =>
        char.IsControl(character)
        || character == NoBreakSpace
        || char.GetUnicodeCategory(character) is UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator;

    private static ArgumentProblem? FindMarkerProblem(string text, IReadOnlyList<string> allowedHosts)
    {
        string normalised = text.Replace('\\', '/');
        foreach (Match marker in LinkMarker().Matches(normalised))
        {
            Group schemeGroup = marker.Groups["scheme"];
            string scheme = schemeGroup.Success ? schemeGroup.Value : Uri.UriSchemeHttps;
            string message = FindCandidateProblem($"{scheme}://{marker.Groups["rest"].Value}", allowedHosts);
            if (message.Length > 0)
            {
                return new ArgumentProblem(ExternalCallRefusal.UrlNotAllowed, message);
            }
        }

        return null;
    }

    // A lookahead, so matches overlap and a marker inside another candidate is found too. The lookbehind keeps a scheme
    // from being matched in the middle of its own name (the "ttps" of "https").
    [GeneratedRegex(
        @"(?=(?:(?<![A-Za-z0-9+.\-])(?:(?<scheme>[A-Za-z][A-Za-z0-9+.\-]*):/+|(?<scheme>https?|wss?|ftp|file):)|//)(?<rest>\S*))",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LinkMarker();

    private static string FindCandidateProblem(string candidate, IReadOnlyList<string> allowedHosts)
    {
        if (!Uri.TryCreate(candidate, UriKind.Absolute, out Uri? url) || url.Host.Length == 0)
        {
            return "A URL argument must be a clean https URL on an allowed host.";
        }

        if (url.Scheme != Uri.UriSchemeHttps)
        {
            return "A URL argument must use https.";
        }

        if (url.UserInfo.Length > 0 || !url.IsDefaultPort)
        {
            return "A URL argument must not contain credentials or a port.";
        }

        return allowedHosts.Any(host => string.Equals(host, url.Host, StringComparison.OrdinalIgnoreCase))
            ? string.Empty
            : $"A URL argument must point to an allowed host; '{url.Host}' is not one.";
    }

    /// <summary>
    /// Gathers every string in the value. Fails closed: returns <see langword="false"/> for a type it does not know how to read
    /// (a <see cref="Uri"/>, a dictionary entry, any other object), because a string hidden there would go unchecked.
    /// </summary>
    private static bool TryCollect(object? value, List<string> strings)
    {
        switch (value)
        {
            case null:
            case bool:
            case sbyte or byte or short or ushort or int or uint or long or ulong:
            case float or double or decimal:
                return true;
            case string text:
                strings.Add(text);
                return true;
            case JsonElement element:
                CollectJson(element, strings);
                return true;
            case System.Collections.IEnumerable items:
                foreach (object? item in items)
                {
                    if (!TryCollect(item, strings))
                    {
                        return false;
                    }
                }

                return true;
            default:
                return false;
        }
    }

    private static void CollectJson(JsonElement element, List<string> strings)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.String:
                strings.Add(element.GetString() ?? string.Empty);
                break;
            case JsonValueKind.Array:
                foreach (JsonElement item in element.EnumerateArray())
                {
                    CollectJson(item, strings);
                }

                break;
            case JsonValueKind.Object:
                foreach (JsonProperty property in element.EnumerateObject())
                {
                    strings.Add(property.Name);
                    CollectJson(property.Value, strings);
                }

                break;
        }
    }
}

/// <summary>Why the arguments of an external tool call were refused.</summary>
/// <param name="Category">The kind of problem, for display and counting.</param>
/// <param name="Message">What the model is told. It may name a host; it never reaches the display.</param>
internal sealed record ArgumentProblem(ExternalCallRefusal Category, string Message);
