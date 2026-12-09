using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using ReqMapper.Agents.Abstractions.Presentation;
using ReqMapper.Agents.Presentation.Narrative;
using ReqMapper.Agents.Presentation.Planning;
using ReqMapper.Agents.Presentation.Rendering;
using ReqMapper.Agents.Presentation.Tests.TestData;

namespace ReqMapper.Agents.Presentation.Tests.Rendering;

public sealed class PptxDeckRendererTests
{
    private static byte[] Render(DeckRequest request, out DeckOutline outline)
    {
        outline = DeckPlanner.Plan(request);

        return PptxDeckRenderer.Render(request, outline, FallbackNarrative.For(request, outline));
    }

    private static string[] Errors(byte[] deck)
    {
        using MemoryStream stream = new(deck);
        using PresentationDocument document = PresentationDocument.Open(stream, false);

        return [.. new OpenXmlValidator().Validate(document).Select(error => $"{error.Path?.XPath}: {error.Description}")];
    }

    private static string[] SlideTexts(byte[] deck)
    {
        using MemoryStream stream = new(deck);
        using PresentationDocument document = PresentationDocument.Open(stream, false);

        return [.. document.PresentationPart!.SlideParts.Select(part => part.Slide!.InnerText)];
    }

    [Theory]
    [InlineData(DeckTone.Executive)]
    [InlineData(DeckTone.Technical)]
    public void A_rendered_deck_passes_the_Open_XML_validator(DeckTone tone)
    {
        DeckRequestBuilder builder = new DeckRequestBuilder().WithMembers(14).WithGaps(7).WithRisks(7);
        byte[] deck = Render(tone == DeckTone.Technical ? builder.Technical().Build() : builder.Build(), out _);

        Errors(deck).ShouldBeEmpty();
    }

    [Fact]
    public void A_rendered_deck_has_one_slide_per_planned_slide()
    {
        byte[] deck = Render(new DeckRequestBuilder().Technical().WithEpics(DeckRequestBuilder.Epic("Portal", 25)).Build(), out DeckOutline outline);

        SlideTexts(deck).Length.ShouldBe(outline.Slides.Count);
    }

    [Fact]
    public void Figures_and_titles_appear_verbatim_on_the_slides()
    {
        DeckRequest request = new DeckRequestBuilder().Build();
        request = request with { Totals = request.Totals with { EstimatedHours = 123.46m, AssignedHours = 80m } };
        byte[] deck = Render(request, out _);

        string all = string.Concat(SlideTexts(deck));

        all.ShouldContain("Harbourview");
        all.ShouldContain("Angular");
        all.ShouldContain("Estimated hours");
        all.ShouldContain("123.5");
        all.ShouldNotContain("123.46");
        all.ShouldContain("Assigned hours");
        all.ShouldContain("75%");
        all.ShouldContain("50%");
    }

    [Fact]
    public void Text_with_markup_characters_and_control_characters_is_written_safely()
    {
        DeckRequest request = new DeckRequestBuilder().Technical().Named("A & B <Co> \u0001\"x\"").Build();

        byte[] deck = Render(request, out _);

        Errors(deck).ShouldBeEmpty();
        string.Concat(SlideTexts(deck)).ShouldContain("A & B <Co> \"x\"");
    }

    [Fact]
    public void A_potential_gap_cell_is_marked_in_the_blueprint_table()
    {
        DeckRequest request = new DeckRequestBuilder().Technical().WithStack(DeckRequestBuilder.Choice("Backend", "Go", "Proposed", gap: true)).Build();

        string.Concat(SlideTexts(Render(request, out _))).ShouldContain("Potential gap");
    }
}
