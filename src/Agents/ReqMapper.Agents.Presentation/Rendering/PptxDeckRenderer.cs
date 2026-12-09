using DocumentFormat.OpenXml.Packaging;
using ReqMapper.Agents.Abstractions.Presentation;
using ReqMapper.Agents.Presentation.Narrative;
using ReqMapper.Agents.Presentation.Planning;
using Pml = DocumentFormat.OpenXml.Presentation;

namespace ReqMapper.Agents.Presentation.Rendering;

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
    private const double TextGap = 1.0;
    private const double FigureRowGap = 0.1;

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
            foreach (DeckSlide slide in outline.Slides)
            {
                slideIds.Add(AddSlide(presentation, layouts, slide, narrative));
            }

            presentation.Presentation = new Pml.Presentation(PresentationXml(DeckTheme.MasterId(presentation), slideIds));
            SetProperties(document, request);
        }

        return stream.ToArray();
    }

    private static string AddSlide(PresentationPart presentation, DeckLayouts layouts, DeckSlide slide, DeckNarrative narrative)
    {
        SlidePart part = presentation.AddNewPart<SlidePart>();
        SlideLayoutPart layout = slide.Kind == SlideKind.Title ? layouts.Title : slide.Table is null ? layouts.TitleAndBody : layouts.TitleAndTable;
        part.AddPart(layout);
        part.Slide = new Pml.Slide(Compose(slide, narrative));

        return presentation.GetIdOfPart(part);
    }

    private static string Compose(DeckSlide slide, DeckNarrative narrative)
    {
        SlideXml xml = new();
        if (slide.Kind == SlideKind.Title)
        {
            xml.AddTitle(slide.Title, opening: true);
            xml.AddSubtitle(slide.Subtitle ?? string.Empty);
            if (slide.ShowsSummary)
            {
                xml.AddOpeningSummary(narrative.Summary);
            }

            return xml.Build();
        }

        xml.AddTitle(slide.Title, opening: false);
        double top = DeckTheme.ContentTop;
        string? text = TextFor(slide, narrative);
        if (text is not null)
        {
            xml.AddText(text, top);
            top += TextGap;
        }

        if (slide.Figures.Count > 0)
        {
            top = xml.AddFigures(slide.Figures, top) + FigureRowGap;
        }

        if (slide.Lines.Count > 0)
        {
            top = xml.AddLines(slide.Lines, top);
        }

        if (slide.Table is not null)
        {
            top = xml.AddTable(slide.Table, top);
        }

        if (slide.MoreLine is not null)
        {
            xml.AddMoreLine(slide.MoreLine, top);
        }

        return xml.Build();
    }

    private static string? TextFor(DeckSlide slide, DeckNarrative narrative)
    {
        if (slide.ShowsSummary)
        {
            return narrative.Summary;
        }

        return slide.Section is null
            ? null
            : narrative.Sections.FirstOrDefault(section => string.Equals(section.Section, slide.Section, StringComparison.Ordinal))?.Text;
    }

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
