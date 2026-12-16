using DocumentFormat.OpenXml.Packaging;
using PlanForge.Agents.Abstractions.Presentation;
using PlanForge.Agents.Presentation.Narrative;
using PlanForge.Agents.Presentation.Planning;
using Pml = DocumentFormat.OpenXml.Presentation;

namespace PlanForge.Agents.Presentation.Rendering;

/// <summary>
/// Writes the planned slides and the narrative into a .pptx with the Open XML SDK (ADR 0051). It decides nothing: the outline holds
/// every slide, row and figure, and the narrative holds the prose.
/// </summary>
internal static class PptxDeckRenderer
{
    private const uint FirstSlideId = 256;
    private const uint MasterId = 2147483648;
    private const long SlideWidthEmu = 12192000;
    private const long SlideHeightEmu = 6858000;
    private const long NotesWidthEmu = 6858000;
    private const long NotesHeightEmu = 9144000;

    /// <summary>Renders the deck.</summary>
    /// <returns>The bytes of the .pptx file.</returns>
    public static byte[] Render(DeckRequest request, DeckOutline outline, DeckNarrative narrative)
    {
        using MemoryStream stream = new();
        using (PresentationDocument document = PresentationDocument.Create(stream, DocumentFormat.OpenXml.PresentationDocumentType.Presentation))
        {
            PresentationPart presentation = document.AddPresentationPart();
            DeckLayouts layouts = DeckTheme.Install(presentation);

            List<string> slideIds = [];
            for (int index = 0; index < outline.Slides.Count; index++)
            {
                slideIds.Add(AddSlide(presentation, layouts, outline.Slides[index], narrative, request.ProjectName, index + 1, outline.Slides.Count));
            }

            presentation.Presentation = new Pml.Presentation(PresentationXml(DeckTheme.MasterId(presentation), slideIds));
            SetProperties(document, request);
        }

        return stream.ToArray();
    }

    private static string AddSlide(PresentationPart presentation, DeckLayouts layouts, DeckSlide slide, DeckNarrative narrative, string projectName, int number, int total)
    {
        SlidePart part = presentation.AddNewPart<SlidePart>();
        part.AddPart(LayoutOf(layouts, slide.Kind));
        string? chartId = slide.Chart is null ? null : ChartXml.AddChart(part, slide.Chart);
        part.Slide = new Pml.Slide(SlideComposer.Compose(slide, narrative, projectName, number, total, chartId));

        return presentation.GetIdOfPart(part);
    }

    private static SlideLayoutPart LayoutOf(DeckLayouts layouts, SlideKind kind) =>
        kind switch
        {
            SlideKind.Cover => layouts.Cover,
            SlideKind.Divider => layouts.Divider,
            _ => layouts.Content,
        };

    private static string PresentationXml(string masterRelationshipId, IReadOnlyList<string> slideRelationshipIds)
    {
        string slides = string.Concat(slideRelationshipIds.Select((id, index) => $"<p:sldId id=\"{FirstSlideId + index}\" r:id=\"{id}\"/>"));

        return $"<p:presentation {DeckTheme.Namespaces}>"
            + $"<p:sldMasterIdLst><p:sldMasterId id=\"{MasterId}\" r:id=\"{masterRelationshipId}\"/></p:sldMasterIdLst>"
            + $"<p:sldIdLst>{slides}</p:sldIdLst>"
            + $"<p:sldSz cx=\"{SlideWidthEmu}\" cy=\"{SlideHeightEmu}\"/><p:notesSz cx=\"{NotesWidthEmu}\" cy=\"{NotesHeightEmu}\"/>"
            + "</p:presentation>";
    }

    private static void SetProperties(PresentationDocument document, DeckRequest request)
    {
        document.PackageProperties.Title = SlideXml.StripInvalidCharacters($"{request.ProjectName} - plan version {request.VersionNumber}");
        document.PackageProperties.Creator = DeckTheme.Wordmark;
        document.PackageProperties.Created = request.VersionCreatedAt.UtcDateTime;
        document.PackageProperties.Modified = request.VersionCreatedAt.UtcDateTime;
    }
}
