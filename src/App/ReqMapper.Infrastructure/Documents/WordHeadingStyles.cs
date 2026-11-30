using System.Globalization;
using System.Xml;
using DocumentFormat.OpenXml.Wordprocessing;

namespace ReqMapper.Infrastructure.Documents;

/// <summary>
/// Which paragraph styles of a Word document are headings, and at what level. A style is a
/// heading when it has an outline level, or when its name is the built-in <c>heading N</c> (the name
/// is the same in every language; the style ID is not: a German Word calls it
/// <c>berschrift2</c>). Styles that inherit their level through <c>basedOn</c> are not followed.
/// </summary>
internal sealed class WordHeadingStyles
{
    private const string StyleElement = "style";
    private const string BuiltInHeadingPrefix = "heading ";

    // Outline levels run 0 to 8 for headings 1 to 9; 9 means body text.
    private const int BodyTextOutlineLevel = 9;

    private readonly Dictionary<string, int> _levelByStyleId;

    private WordHeadingStyles(Dictionary<string, int> levelByStyleId) => _levelByStyleId = levelByStyleId;

    /// <summary>A document without a styles part has no heading styles.</summary>
    public static WordHeadingStyles None { get; } = new([]);

    /// <summary>Reads the styles part forward-only, keeping one style in memory at a time.</summary>
    /// <param name="stylesPart">The XML of <c>word/styles.xml</c>.</param>
    /// <param name="maxElementCharacters">The most characters of markup one style may have.</param>
    public static WordHeadingStyles Read(Stream stylesPart, int maxElementCharacters)
    {
        ArgumentNullException.ThrowIfNull(stylesPart);

        Dictionary<string, int> levels = [];
        using XmlReader reader = PartXml.CreateReader(stylesPart);

        while (PartXml.ReadNext(reader, IsStyle, maxElementCharacters) is PartElement element)
        {
            AddIfHeading(levels, new Style(element.OuterXml));
        }

        return new WordHeadingStyles(levels);
    }

    /// <summary>The heading level (1 for the top level) of a style, or <see langword="null"/> for body text.</summary>
    public int? LevelOf(string? styleId) =>
        styleId is not null && _levelByStyleId.TryGetValue(styleId, out int level) ? level : null;

    /// <summary>The heading level of a direct <c>w:outlineLvl</c> on a paragraph or style, or <see langword="null"/>.</summary>
    public static int? LevelFromOutline(OutlineLevel? outline) =>
        outline?.Val?.Value is int value and < BodyTextOutlineLevel and >= 0 ? value + 1 : null;

    private static bool IsStyle(string xmlNamespace, string localName) =>
        xmlNamespace == PartXml.WordprocessingNamespace && localName == StyleElement;

    private static void AddIfHeading(Dictionary<string, int> levels, Style style)
    {
        string? styleId = style.StyleId?.Value;
        if (styleId is null)
        {
            return;
        }

        int? level = LevelFromOutline(style.StyleParagraphProperties?.OutlineLevel)
            ?? LevelFromBuiltInName(style.StyleName?.Val?.Value);
        if (level is int heading)
        {
            levels[styleId] = heading;
        }
    }

    private static int? LevelFromBuiltInName(string? styleName)
    {
        if (styleName is null || !styleName.StartsWith(BuiltInHeadingPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return int.TryParse(styleName.AsSpan(BuiltInHeadingPrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out int level)
            && level > 0
            ? level
            : null;
    }
}
