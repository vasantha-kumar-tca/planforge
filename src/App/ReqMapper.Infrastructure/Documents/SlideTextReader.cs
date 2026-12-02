using System.Text;
using System.Xml;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Presentation;
using ReqMapper.Application.Contracts.Models.Documents;

using Drawing = DocumentFormat.OpenXml.Drawing;

namespace ReqMapper.Infrastructure.Documents;

/// <summary>
/// Reads the text of one slide, forward-only: one line per paragraph. The paragraphs of a title or
/// centred-title placeholder are level 1 headings, so a chunk's heading path is the slide's title.
/// Table cells and grouped shapes are read; speaker notes, charts and SmartArt are not (they are other parts).
/// </summary>
internal static class SlideTextReader
{
    private const int TitleLevel = 1;
    private const string ShapeElement = "sp";
    private const string ParagraphElement = "p";

    /// <param name="slideXml">The slide part's XML, already capped by the caller.</param>
    /// <param name="firstLineNumber">The number of the first line returned; numbering runs on across slides.</param>
    /// <param name="maxElementCharacters">The most characters of markup one shape or paragraph may have.</param>
    public static IReadOnlyList<ExtractedLine> Read(Stream slideXml, int firstLineNumber, int maxElementCharacters)
    {
        ArgumentNullException.ThrowIfNull(slideXml);

        List<ExtractedLine> lines = [];
        using XmlReader reader = PartXml.CreateReader(slideXml);

        // A shape is read whole (it is small) so its placeholder type is known for its paragraphs;
        // a paragraph met on its own is body text, such as a table cell's.
        while (PartXml.ReadNext(reader, IsShapeOrParagraph, maxElementCharacters) is PartElement element)
        {
            if (element.LocalName == ShapeElement)
            {
                var shape = new Shape(element.OuterXml);
                AddParagraphs(lines, shape.TextBody?.Elements<Drawing.Paragraph>() ?? [], IsTitle(shape), firstLineNumber);
            }
            else
            {
                AddParagraphs(lines, [new Drawing.Paragraph(element.OuterXml)], isTitle: false, firstLineNumber);
            }
        }

        return lines;
    }

    private static bool IsShapeOrParagraph(string xmlNamespace, string localName) =>
        (xmlNamespace == PartXml.PresentationNamespace && localName == ShapeElement)
        || (xmlNamespace == PartXml.DrawingNamespace && localName == ParagraphElement);

    private static bool IsTitle(Shape shape)
    {
        PlaceholderValues? type = shape.NonVisualShapeProperties?.ApplicationNonVisualDrawingProperties?.PlaceholderShape?.Type?.Value;
        return type == PlaceholderValues.Title || type == PlaceholderValues.CenteredTitle;
    }

    private static void AddParagraphs(List<ExtractedLine> lines, IEnumerable<Drawing.Paragraph> paragraphs, bool isTitle, int firstLineNumber)
    {
        foreach (Drawing.Paragraph paragraph in paragraphs)
        {
            string text = TextOf(paragraph);
            if (text.Length > 0)
            {
                lines.Add(new ExtractedLine(firstLineNumber + lines.Count, text, isTitle ? TitleLevel : null));
            }
        }
    }

    private static string TextOf(Drawing.Paragraph paragraph)
    {
        var text = new StringBuilder();
        foreach (OpenXmlElement element in paragraph.Descendants())
        {
            switch (element)
            {
                case Drawing.Text run:
                    text.Append(run.Text);
                    break;
                case Drawing.Break:
                    text.Append(' ');
                    break;
            }
        }

        return text.ToString().Trim();
    }
}
