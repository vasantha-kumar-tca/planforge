using System.Globalization;
using System.Text.RegularExpressions;
using PlanForge.Agents.Abstractions.Presentation;

namespace PlanForge.Application.Helpers.Plans;

/// <summary>Names a deck file: <c>harbourview-library-v3-executive.pptx</c>. The project name becomes a short, safe slug.</summary>
internal static partial class DeckFileName
{
    private const int MaxSlugLength = 60;
    private const string FallbackSlug = "plan";
    private const string Extension = ".pptx";

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NotLetterOrDigit();

    public static string Of(string projectName, int versionNumber, DeckTone tone)
    {
        ArgumentNullException.ThrowIfNull(projectName);

        return string.Create(CultureInfo.InvariantCulture, $"{Slug(projectName)}-v{versionNumber}-{tone.ToString().ToLowerInvariant()}{Extension}");
    }

    private static string Slug(string projectName)
    {
        string slug = NotLetterOrDigit().Replace(projectName.ToLowerInvariant(), "-").Trim('-');
        if (slug.Length > MaxSlugLength)
        {
            slug = slug[..MaxSlugLength].Trim('-');
        }

        return slug.Length == 0 ? FallbackSlug : slug;
    }
}
