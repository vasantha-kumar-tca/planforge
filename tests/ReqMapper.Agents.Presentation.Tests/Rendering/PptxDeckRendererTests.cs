using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using DocumentFormat.OpenXml.Validation;
using ReqMapper.Agents.Abstractions.Presentation;
using ReqMapper.Agents.Presentation.Fitting;
using ReqMapper.Agents.Presentation.Narrative;
using ReqMapper.Agents.Presentation.Planning;
using ReqMapper.Agents.Presentation.Rendering;
using ReqMapper.Agents.Presentation.Tests.TestData;
using A = DocumentFormat.OpenXml.Drawing;
using C = DocumentFormat.OpenXml.Drawing.Charts;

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

    public static TheoryData<DeckTone> Tones => new() { DeckTone.Executive, DeckTone.Technical };

    [Theory]
    [MemberData(nameof(Tones))]
    public void The_longest_plan_passes_the_Open_XML_validator(DeckTone tone)
    {
        Errors(Render(DeckRequestBuilder.Northmere(tone), out _)).ShouldBeEmpty();
    }

    [Theory]
    [MemberData(nameof(Tones))]
    public void A_deck_with_no_gaps_and_no_risks_passes_the_validator_and_says_none_found(DeckTone tone)
    {
        DeckRequestBuilder builder = new DeckRequestBuilder().WithoutGapsAndRisks();
        byte[] deck = Render((tone == DeckTone.Technical ? builder.Technical() : builder).Build(), out _);

        Errors(deck).ShouldBeEmpty();
        string all = string.Concat(SlideTexts(deck));
        all.ShouldContain("No skill gaps found");
        all.ShouldContain("No risks found");
    }

    [Fact]
    public void The_embedded_workbook_of_each_chart_holds_the_values_the_chart_shows()
    {
        DeckRequest request = new DeckRequestBuilder().Technical().Members(new DeckMember("Asha", 160m, 150m, 93.75m), new DeckMember("Ben", 160m, 80m, 50m)).Build();
        byte[] deck = Render(request, out DeckOutline outline);

        DeckChart[] expected = [.. outline.Slides.Select(slide => slide.Chart).OfType<DeckChart>()];
        List<(string Category, decimal Value)[]> sheets = ChartSheets(deck);

        sheets.Count.ShouldBe(expected.Length);
        for (int index = 0; index < expected.Length; index++)
        {
            sheets[index].ShouldBe([.. expected[index].Bars.Select(bar => (bar.Category, bar.Value))]);
        }
    }

    [Fact]
    public void A_member_over_the_ceiling_has_the_over_colour_and_the_over_label()
    {
        DeckRequest request = new DeckRequestBuilder().Members(new DeckMember("Asha", 160m, 150m, 93.75m), new DeckMember("Ben", 160m, 80m, 50m)).Build();
        byte[] deck = Render(request, out _);

        using MemoryStream stream = new(deck);
        using PresentationDocument document = PresentationDocument.Open(stream, false);
        ChartPart utilisation = document.PresentationPart!.SlideParts.SelectMany(part => part.ChartParts).First();

        utilisation.ChartSpace!.Descendants<C.DataPoint>().Count().ShouldBe(1);
        utilisation.ChartSpace.InnerXml.ShouldContain(DeckTheme.OverColor);
        utilisation.ChartSpace.InnerText.ShouldContain("Asha (over)");
    }

    [Theory]
    [MemberData(nameof(Tones))]
    public void No_text_body_relies_on_autofit(DeckTone tone)
    {
        byte[] deck = Render(DeckRequestBuilder.Northmere(tone), out _);

        using MemoryStream stream = new(deck);
        using PresentationDocument document = PresentationDocument.Open(stream, false);
        A.BodyProperties[] bodies = [.. document.PresentationPart!.SlideParts.SelectMany(part => part.Slide!.Descendants<A.BodyProperties>()).Where(body => body.Parent is DocumentFormat.OpenXml.Presentation.TextBody { InnerText.Length: > 0 })];

        bodies.ShouldNotBeEmpty();
        bodies.Count(body => body.GetFirstChild<A.NoAutoFit>() == null).ShouldBe(0);
    }

    [Theory]
    [MemberData(nameof(Tones))]
    public void Every_table_row_is_written_as_tall_as_the_measured_height(DeckTone tone)
    {
        byte[] deck = Render(DeckRequestBuilder.Northmere(tone), out DeckOutline outline);

        using MemoryStream stream = new(deck);
        using PresentationDocument document = PresentationDocument.Open(stream, false);
        SlidePart[] ordered =
        [
            .. document.PresentationPart!.Presentation!.SlideIdList!.Elements<DocumentFormat.OpenXml.Presentation.SlideId>()
                .Select(id => (SlidePart)document.PresentationPart.GetPartById(id.RelationshipId!.Value!)),
        ];
        int tables = 0;
        for (int index = 0; index < outline.Slides.Count; index++)
        {
            DeckTable? table = outline.Slides[index].Table;
            if (table is null)
            {
                continue;
            }

            TableLayout layout = table.Layout();
            long[] written = [.. ordered[index].Slide!.Descendants<A.TableRow>().Select(row => row.Height!.Value)];
            written.ShouldBe([.. layout.RowHeights.Prepend(layout.HeaderHeight).Select(DeckTheme.Emu)]);
            tables++;
        }

        ordered.Length.ShouldBe(outline.Slides.Count);
        tables.ShouldBeGreaterThan(0);
    }

    [Fact]
    public void The_theme_uses_the_Aptos_font()
    {
        byte[] deck = Render(new DeckRequestBuilder().Build(), out _);

        using MemoryStream stream = new(deck);
        using PresentationDocument document = PresentationDocument.Open(stream, false);
        A.FontScheme fonts = document.PresentationPart!.SlideMasterParts.First().ThemePart!.Theme!.ThemeElements!.FontScheme!;

        fonts.MajorFont!.LatinFont!.Typeface!.Value.ShouldBe("Aptos");
        fonts.MinorFont!.LatinFont!.Typeface!.Value.ShouldBe("Aptos");
    }

    // Writes the sample decks to the folder named by REQMAPPER_SAMPLE_DECKS when it is set, so a person can open them in PowerPoint.
    // Without the variable the test writes nothing.
    [Fact]
    public void Sample_decks_are_written_when_a_folder_is_named()
    {
        string? folder = Environment.GetEnvironmentVariable("REQMAPPER_SAMPLE_DECKS");
        if (string.IsNullOrWhiteSpace(folder))
        {
            return;
        }

        Directory.CreateDirectory(folder);
        foreach (DeckTone tone in new[] { DeckTone.Executive, DeckTone.Technical })
        {
            File.WriteAllBytes(Path.Combine(folder, $"northmere-{tone}.pptx"), Render(DeckRequestBuilder.Northmere(tone), out _));
            File.WriteAllBytes(Path.Combine(folder, $"talentpool-{tone}.pptx"), Render(DeckRequestBuilder.TalentPool(tone), out _));
        }
    }

    private static List<(string Category, decimal Value)[]> ChartSheets(byte[] deck)
    {
        using MemoryStream stream = new(deck);
        using PresentationDocument document = PresentationDocument.Open(stream, false);
        List<(string, decimal)[]> sheets = [];
        foreach (ChartPart chart in document.PresentationPart!.SlideParts.SelectMany(part => part.ChartParts))
        {
            using Stream workbookStream = chart.EmbeddedPackagePart!.GetStream();
            using MemoryStream copy = new();
            workbookStream.CopyTo(copy);
            copy.Position = 0;
            using SpreadsheetDocument workbook = SpreadsheetDocument.Open(copy, false);
            Row[] rows = [.. workbook.WorkbookPart!.WorksheetParts.Single().Worksheet!.Descendants<Row>().Skip(1)];
            sheets.Add([.. rows.Select(row => (row.Elements<Cell>().First().InnerText, decimal.Parse(row.Elements<Cell>().Last().CellValue!.Text, System.Globalization.CultureInfo.InvariantCulture)))]);
        }

        return sheets;
    }
}
