using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Presentation;
using Drawing = DocumentFormat.OpenXml.Drawing;

namespace ReqMapper.Testing.Documents;

/// <summary>One slide of a presentation read back for a test: its title and every piece of text on it, in reading order.</summary>
/// <param name="Title">The text of the title placeholder, or an empty string when the slide has none.</param>
/// <param name="Texts">Every run of text on the slide, title included.</param>
public sealed record DeckSlideText(string Title, IReadOnlyList<string> Texts)
{
    /// <summary>All the text of the slide as one string, for a "contains" check.</summary>
    public string AllText => string.Join('\n', Texts);
}

/// <summary>Reads a .pptx the way a test wants to see it: slide by slide, in display order.</summary>
public static class DeckReader
{
    /// <summary>The slides of <paramref name="deck"/> in the order the presentation shows them.</summary>
    public static IReadOnlyList<DeckSlideText> Read(byte[] deck)
    {
        ArgumentNullException.ThrowIfNull(deck);

        using var stream = new MemoryStream(deck);
        using PresentationDocument document = PresentationDocument.Open(stream, isEditable: false);
        PresentationPart presentation = document.PresentationPart
            ?? throw new InvalidOperationException("The file has no presentation part.");
        SlideIdList slideIds = presentation.Presentation?.SlideIdList
            ?? throw new InvalidOperationException("The presentation lists no slides.");

        return [.. slideIds.Elements<SlideId>().Select(id => ReadSlide((SlidePart)presentation.GetPartById(id.RelationshipId?.Value ?? string.Empty)))];
    }

    private static DeckSlideText ReadSlide(SlidePart part)
    {
        Slide slide = part.Slide ?? throw new InvalidOperationException("A slide part has no slide.");
        string title = slide.Descendants<Shape>()
            .Where(IsTitle)
            .Select(shape => string.Concat(shape.Descendants<Drawing.Text>().Select(text => text.Text)))
            .FirstOrDefault() ?? string.Empty;

        return new DeckSlideText(title, [.. slide.Descendants<Drawing.Text>().Select(text => text.Text)]);
    }

    private static bool IsTitle(Shape shape)
    {
        PlaceholderValues? type = shape.NonVisualShapeProperties?.ApplicationNonVisualDrawingProperties?.PlaceholderShape?.Type?.Value;

        return type == PlaceholderValues.Title || type == PlaceholderValues.CenteredTitle;
    }
}
