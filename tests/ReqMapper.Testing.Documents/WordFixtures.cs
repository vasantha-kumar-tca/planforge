using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;

namespace ReqMapper.Testing.Documents;

/// <summary>Builds .docx files for tests with the Open XML SDK.</summary>
public static class WordFixtures
{
    private const int DefinedHeadingLevels = 3;

    /// <summary>The style ID of heading <paramref name="level"/>, as English Word writes it.</summary>
    public static string HeadingStyleId(int level) => $"Heading{level}";

    /// <summary>A heading paragraph in the English built-in style.</summary>
    public static Paragraph Heading(int level, string text) => StyledParagraph(HeadingStyleId(level), text);

    /// <summary>A paragraph in the style with the given ID.</summary>
    public static Paragraph StyledParagraph(string styleId, string text) =>
        new(new ParagraphProperties(new ParagraphStyleId { Val = styleId }), new Run(new Text(text)));

    /// <summary>A body paragraph with no style.</summary>
    public static Paragraph Body(string text) => new(new Run(new Text(text)));

    /// <summary>A paragraph that is a heading by its own outline level only, with no heading style.</summary>
    public static Paragraph WithOutlineLevel(int level, string text) =>
        new(new ParagraphProperties(new OutlineLevel { Val = level - 1 }), new Run(new Text(text)));

    /// <summary>A paragraph with a tab between two words.</summary>
    public static Paragraph WithTab(string before, string after) =>
        new(new Run(new Text(before), new TabChar(), new Text(after)));

    /// <summary>A one-row table with one paragraph per cell.</summary>
    public static Table TableRow(params string[] cells) =>
        new(new TableRow(cells.Select(cell => new TableCell(Body(cell)))));

    /// <summary>
    /// A .docx with the given body elements. The styles part defines the English heading styles 1 to 3
    /// and the <paramref name="extraStyles"/>.
    /// </summary>
    public static byte[] Document(IEnumerable<OpenXmlElement> body, params Style[] extraStyles)
    {
        using var buffer = new MemoryStream();
        using (WordprocessingDocument document = WordprocessingDocument.Create(buffer, WordprocessingDocumentType.Document))
        {
            MainDocumentPart main = document.AddMainDocumentPart();
            main.Document = new Document(new Body(body));
            main.AddNewPart<StyleDefinitionsPart>().Styles = new Styles(
                [.. Enumerable.Range(1, DefinedHeadingLevels).Select(level => HeadingStyle(HeadingStyleId(level), $"heading {level}")), .. extraStyles]);
        }

        return buffer.ToArray();
    }

    /// <summary>A paragraph style by ID and name, with no outline level of its own.</summary>
    public static Style HeadingStyle(string styleId, string styleName) =>
        new(new StyleName { Val = styleName }) { Type = StyleValues.Paragraph, StyleId = styleId };

    /// <summary>A style that declares an outline level (1 for the top level) and has an ordinary name.</summary>
    public static Style OutlineStyle(string styleId, int level) =>
        new(new StyleName { Val = styleId }, new StyleParagraphProperties(new OutlineLevel { Val = level - 1 }))
        {
            Type = StyleValues.Paragraph,
            StyleId = styleId,
        };
}
