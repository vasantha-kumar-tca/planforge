using System.Globalization;
using System.Text;

namespace PlanForge.Domain.Documents;

/// <summary>
/// The file name as shown to people, cleaned of anything unsafe or confusing. It is text for the
/// screen only: stored files are named by <see cref="DocumentId"/>, so this is never part of a path.
/// Cleaning keeps only the last path segment, removes control and format characters (such as the
/// bidirectional override U+202E that makes <c>exe.txt</c> look like <c>txt.exe</c>), collapses
/// whitespace, and cuts a name over <see cref="MaxLength"/> in the middle so the extension stays.
/// </summary>
public sealed record DisplayFileName
{
    public const int MaxLength = 255;
    public const string UntitledValue = "Untitled document";
    public const string PastedValue = "Pasted text";

    private static readonly char[] _pathSeparators = ['/', '\\'];

    private DisplayFileName(string value)
    {
        Value = value;
        Extension = ExtensionOf(value);
    }

    /// <summary>The name for pasted text.</summary>
    public static DisplayFileName Pasted { get; } = new(PastedValue);

    public string Value { get; }

    /// <summary>The extension in lower case with its dot (<c>.md</c>), or empty when there is none.</summary>
    public string Extension { get; }

    /// <summary>Cleans any text a client sent. It never fails: an empty result becomes <see cref="UntitledValue"/>.</summary>
    public static DisplayFileName Create(string? fileName)
    {
        string name = Clean(LastSegment(fileName ?? string.Empty));

        return new DisplayFileName(name.Length == 0 ? UntitledValue : CutToMaxLength(name));
    }

    private static string LastSegment(string path) => path[(path.LastIndexOfAny(_pathSeparators) + 1)..];

    private static string Clean(string segment)
    {
        var builder = new StringBuilder(segment.Length);

        foreach (Rune rune in segment.EnumerateRunes())
        {
            if (Rune.IsWhiteSpace(rune))
            {
                AppendSpaceBetweenWords(builder);
            }
            else if (!IsInvisibleControl(rune))
            {
                builder.Append(rune);
            }
        }

        return builder.ToString().TrimEnd();
    }

    private static void AppendSpaceBetweenWords(StringBuilder builder)
    {
        if (builder.Length > 0 && builder[builder.Length - 1] != ' ')
        {
            builder.Append(' ');
        }
    }

    private static bool IsInvisibleControl(Rune rune) =>
        Rune.GetUnicodeCategory(rune) is UnicodeCategory.Control or UnicodeCategory.Format;

    private static string CutToMaxLength(string name)
    {
        if (name.Length <= MaxLength)
        {
            return name;
        }

        int extensionStart = ExtensionStart(name);
        int extensionLength = extensionStart < 0 ? 0 : name.Length - extensionStart;
        if (extensionStart < 0 || extensionLength >= MaxLength)
        {
            return CutText(name, MaxLength);
        }

        string stem = CutText(name[..extensionStart], MaxLength - extensionLength).TrimEnd();
        return stem + name[extensionStart..];
    }

    // Never leaves half of a surrogate pair, which is not valid text.
    private static string CutText(string text, int length)
    {
        string cut = text[..length];
        return char.IsHighSurrogate(cut[^1]) ? cut[..^1] : cut;
    }

    private static string ExtensionOf(string name)
    {
        int start = ExtensionStart(name);
        return start < 0 ? string.Empty : name[start..].ToLowerInvariant();
    }

    // A leading dot (".gitignore") or a trailing one ("notes.") is not an extension.
    private static int ExtensionStart(string name)
    {
        int lastDot = name.LastIndexOf('.');
        return lastDot > 0 && lastDot < name.Length - 1 ? lastDot : -1;
    }
}
