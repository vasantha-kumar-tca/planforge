using DocumentFormat.OpenXml.Packaging;
using ReqMapper.Agents.Abstractions.Presentation;
using ReqMapper.Agents.Presentation.Narrative;
using ReqMapper.Agents.Presentation.Planning;
using ReqMapper.Agents.Presentation.Rendering;
using ReqMapper.Agents.Presentation.Tests.TestData;
using P = DocumentFormat.OpenXml.Presentation;

namespace ReqMapper.Agents.Presentation.Tests.Rendering;

/// <summary>Reads the rendered shapes back and checks where they sit: the deck as PowerPoint will draw it, not the plan.</summary>
public sealed class SlideLayoutTests
{
    private const double EmuPerInch = 914400;
    private const double Tolerance = 0.001;

    public static TheoryData<string, DeckTone> Fixtures { get; } = new()
    {
        { "Northmere", DeckTone.Executive },
        { "Northmere", DeckTone.Technical },
        { "TalentPool", DeckTone.Executive },
        { "TalentPool", DeckTone.Technical },
    };

    private sealed record Shape(string Name, double Left, double Top, double Width, double Height, string? Anchor)
    {
        public double Bottom => Top + Height;
    }

    private static DeckRequest Fixture(string name, DeckTone tone) =>
        name == "Northmere" ? DeckRequestBuilder.Northmere(tone) : DeckRequestBuilder.TalentPool(tone);

    private static List<Shape[]> RenderedSlides(DeckRequest request)
    {
        DeckOutline outline = DeckPlanner.Plan(request);
        byte[] deck = PptxDeckRenderer.Render(request, outline, FallbackNarrative.For(request, outline));
        using MemoryStream stream = new(deck);
        using PresentationDocument document = PresentationDocument.Open(stream, false);
        PresentationPart presentation = document.PresentationPart!;

        return
        [
            .. presentation.Presentation!.SlideIdList!.Elements<P.SlideId>()
                .Select(id => (SlidePart)presentation.GetPartById(id.RelationshipId!.Value!))
                .Select(part => Shapes(part.Slide!)),
        ];
    }

    private static Shape[] Shapes(P.Slide slide) =>
    [
        .. slide.Descendants<P.Shape>().Select(shape => ToShape(
            shape.NonVisualShapeProperties!.NonVisualDrawingProperties!.Name!.Value!,
            shape.ShapeProperties!.Transform2D,
            shape.TextBody?.BodyProperties?.Anchor?.InnerText)),
        .. slide.Descendants<P.GraphicFrame>().Select(frame => ToShape(
            frame.NonVisualGraphicFrameProperties!.NonVisualDrawingProperties!.Name!.Value!,
            frame.Transform,
            anchor: null)),
    ];

    private static Shape ToShape(string name, DocumentFormat.OpenXml.Drawing.Transform2D? transform, string? anchor) =>
        new(name, Inches(transform!.Offset!.X!.Value), Inches(transform.Offset.Y!.Value), Inches(transform.Extents!.Cx!.Value), Inches(transform.Extents.Cy!.Value), anchor);

    private static Shape ToShape(string name, P.Transform? transform, string? anchor) =>
        new(name, Inches(transform!.Offset!.X!.Value), Inches(transform.Offset.Y!.Value), Inches(transform.Extents!.Cx!.Value), Inches(transform.Extents.Cy!.Value), anchor);

    private static double Inches(long emu) => emu / EmuPerInch;

    [Theory]
    [MemberData(nameof(Fixtures))]
    public void The_content_of_a_chart_side_panel_ends_above_the_panel_bottom(string fixture, DeckTone tone)
    {
        int panels = 0;
        foreach (Shape[] slide in RenderedSlides(Fixture(fixture, tone)).Where(shapes => shapes.Any(shape => shape.Name == "Chart")))
        {
            Shape panel = slide.Single(shape => shape.Name == "Side panel");
            Shape[] content = [.. slide.Where(shape => shape.Name is "Figure" or "Figure label" or "Heading" or "Side line")];

            content.ShouldNotBeEmpty();
            content.ShouldAllBe(shape => shape.Top >= panel.Top && shape.Bottom <= panel.Bottom + Tolerance);
            panels++;
        }

        panels.ShouldBeGreaterThan(0);
    }

    [Theory]
    [MemberData(nameof(Fixtures))]
    public void The_chart_starts_right_below_the_narrative_and_never_below_the_reserved_room(string fixture, DeckTone tone)
    {
        foreach (Shape[] slide in RenderedSlides(Fixture(fixture, tone)).Where(shapes => shapes.Any(shape => shape.Name == "Chart") && shapes.Any(shape => shape.Name == "Narrative")))
        {
            Shape narrative = slide.Single(shape => shape.Name == "Narrative");
            Shape chart = slide.Single(shape => shape.Name == "Chart");

            chart.Top.ShouldBe(narrative.Bottom + DeckTheme.NarrativeGap, Tolerance);
            chart.Top.ShouldBeLessThanOrEqualTo(DeckTheme.ContentTop + DeckTheme.NarrativeReserve + Tolerance);
        }
    }

    [Fact]
    public void A_short_narrative_leaves_no_big_gap_above_the_chart()
    {
        DeckRequest request = DeckRequestBuilder.TalentPool(DeckTone.Executive);
        DeckOutline outline = DeckPlanner.Plan(request);
        DeckNarrative narrative = FallbackNarrative.For(request, outline) with { Summary = "Short." };
        byte[] deck = PptxDeckRenderer.Render(request, outline, narrative);
        using MemoryStream stream = new(deck);
        using PresentationDocument document = PresentationDocument.Open(stream, false);

        P.GraphicFrame[] charts = [.. document.PresentationPart!.SlideParts.SelectMany(part => part.Slide!.Descendants<P.GraphicFrame>()).Where(frame => frame.NonVisualGraphicFrameProperties!.NonVisualDrawingProperties!.Name!.Value == "Chart")];

        charts.ShouldNotBeEmpty();
        charts.Select(frame => Inches(frame.Transform!.Offset!.Y!.Value)).ShouldAllBe(top => top < DeckTheme.ContentTop + DeckTheme.NarrativeReserve);
    }

    [Theory]
    [MemberData(nameof(Fixtures))]
    public void The_cover_title_is_anchored_to_the_top_with_the_version_right_below_it(string fixture, DeckTone tone)
    {
        Shape[] cover = RenderedSlides(Fixture(fixture, tone))[0];

        Shape tone1 = cover.Single(shape => shape.Name == "Tone");
        Shape title = cover.Single(shape => shape.Name == "Title");
        Shape version = cover.Single(shape => shape.Name == "Version");

        title.Anchor.ShouldBe("t");
        title.Top.ShouldBeGreaterThanOrEqualTo(tone1.Bottom);
        title.Top.ShouldBeLessThan(tone1.Bottom + 0.3);
        version.Top.ShouldBeGreaterThanOrEqualTo(title.Bottom);
        version.Top.ShouldBeLessThan(title.Bottom + 0.3);
    }

    [Theory]
    [MemberData(nameof(Fixtures))]
    public void The_summary_cards_and_the_text_below_them_use_the_height_of_the_slide(string fixture, DeckTone tone)
    {
        Shape[] summary = RenderedSlides(Fixture(fixture, tone))[1];

        Shape[] cards = [.. summary.Where(shape => shape.Name == "Card")];
        Shape narrative = summary.Single(shape => shape.Name == "Narrative");

        cards.Length.ShouldBe(4);
        narrative.Top.ShouldBeGreaterThan(cards.Max(card => card.Bottom));
        narrative.Bottom.ShouldBeLessThanOrEqualTo(DeckTheme.ContentBottom + Tolerance);
        cards.Max(card => card.Bottom).ShouldBeGreaterThan(DeckTheme.ContentTop + 2);
    }

    [Theory]
    [MemberData(nameof(Fixtures))]
    public void Every_shape_on_a_content_slide_ends_above_the_footer_rule(string fixture, DeckTone tone)
    {
        foreach (Shape[] slide in RenderedSlides(Fixture(fixture, tone)).Where(shapes => shapes.Any(shape => shape.Name == "Footer")))
        {
            slide.Where(shape => shape.Name is not ("Footer" or "Slide number")).ShouldAllBe(shape => shape.Bottom <= DeckTheme.FooterRuleTop + Tolerance);
        }
    }
}
