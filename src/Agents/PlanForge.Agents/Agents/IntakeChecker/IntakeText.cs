using System.Globalization;

namespace PlanForge.Agents.Agents.IntakeChecker;

/// <summary>Bounds untrusted text (model fragments, file names) before it goes into a sentence a user reads.</summary>
internal static class IntakeText
{
    private const string Ellipsis = "…";

    /// <summary>Control and format characters become spaces, runs of spaces collapse to one, the ends are trimmed, and the result is cut to <paramref name="maxCharacters"/>.</summary>
    public static string Clean(string? text, int maxCharacters)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        string spaced = new([.. text.Select(character => IsInvisible(character) ? ' ' : character)]);
        string collapsed = string.Join(' ', spaced.Split(' ', StringSplitOptions.RemoveEmptyEntries));

        return collapsed.Length <= maxCharacters ? collapsed : collapsed[..maxCharacters].TrimEnd();
    }

    /// <summary>Control and Unicode format characters (such as the right-to-left override) can disguise text, so they never reach a sentence.</summary>
    private static bool IsInvisible(char character) =>
        char.IsControl(character) || char.GetUnicodeCategory(character) == UnicodeCategory.Format;

    /// <summary>A file name in quotes. A name longer than <see cref="IntakeLimits.MaxFileNameCharacters"/> is cut to one character less plus an ellipsis.</summary>
    public static string QuotedFileName(string fileName)
    {
        string cleaned = Clean(fileName, int.MaxValue);
        string shown = cleaned.Length <= IntakeLimits.MaxFileNameCharacters
            ? cleaned
            : cleaned[..(IntakeLimits.MaxFileNameCharacters - 1)] + Ellipsis;

        return $"\"{shown}\"";
    }

    /// <summary>Cuts to <paramref name="maxCharacters"/> with a trailing ellipsis; text that already fits is returned as it is.</summary>
    public static string CutWithEllipsis(string text, int maxCharacters) =>
        text.Length <= maxCharacters ? text : text[..(maxCharacters - 1)].TrimEnd() + Ellipsis;
}
