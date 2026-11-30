using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Presentation;
using Drawing = DocumentFormat.OpenXml.Drawing;

namespace ReqMapper.Testing.Documents;

/// <summary>One slide of a test presentation: an optional title and body lines.</summary>
/// <param name="Title">The text of the title placeholder, or <see langword="null"/> for a slide without one.</param>
/// <param name="BodyLines">One shape each, without a placeholder type.</param>
public sealed record SlideSpec(string? Title, params string[] BodyLines);

/// <summary>Builds .pptx files for tests with the Open XML SDK.</summary>
public static class PowerPointFixtures
{
    private const uint FirstSlideId = 256;

    /// <summary>A .pptx whose slide list shows the slides in the order given.</summary>
    public static byte[] Presentation(params SlideSpec[] slides) => Presentation(slides, [.. Enumerable.Range(0, slides.Length)]);

    /// <summary>
    /// A .pptx whose slide list shows <paramref name="slides"/> in <paramref name="displayOrder"/> (indexes into
    /// <paramref name="slides"/>), so a test can store the slide parts in a different order than they are shown.
    /// </summary>
    public static byte[] Presentation(IReadOnlyList<SlideSpec> slides, IReadOnlyList<int> displayOrder)
    {
        using var buffer = new MemoryStream();
        using (PresentationDocument document = PresentationDocument.Create(buffer, PresentationDocumentType.Presentation))
        {
            PresentationPart presentation = document.AddPresentationPart();
            presentation.Presentation = new Presentation();

            string[] relationshipIds = [.. slides.Select(slide => AddSlide(presentation, slide))];
            presentation.Presentation.SlideIdList = new SlideIdList(
                displayOrder.Select((storedIndex, position) =>
                    new SlideId { Id = FirstSlideId + (uint)position, RelationshipId = relationshipIds[storedIndex] }));
        }

        return buffer.ToArray();
    }

    private static string AddSlide(PresentationPart presentation, SlideSpec spec)
    {
        SlidePart part = presentation.AddNewPart<SlidePart>();
        var shapes = new ShapeTree();
        if (spec.Title is not null)
        {
            shapes.Append(TextShape(spec.Title, PlaceholderValues.Title));
        }

        foreach (string line in spec.BodyLines)
        {
            shapes.Append(TextShape(line, placeholder: null));
        }

        part.Slide = new Slide(new CommonSlideData(shapes));

        return presentation.GetIdOfPart(part);
    }

    private static Shape TextShape(string text, PlaceholderValues? placeholder)
    {
        var properties = new ApplicationNonVisualDrawingProperties();
        if (placeholder is PlaceholderValues type)
        {
            properties.Append(new PlaceholderShape { Type = type });
        }

        return new Shape(
            new NonVisualShapeProperties(new NonVisualDrawingProperties { Id = 1, Name = "Shape" }, new NonVisualShapeDrawingProperties(), properties),
            new ShapeProperties(),
            new TextBody(new Drawing.BodyProperties(), new Drawing.Paragraph(new Drawing.Run(new Drawing.Text(text)))));
    }
}
