using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Agents.Agents.RequirementsAnalyst;
using ReqMapper.Agents.Analysis;
using ReqMapper.Agents.Tests.TestDoubles;

namespace ReqMapper.Agents.Tests.Analysis;

public sealed class ChunkAnalysisVerifierTests
{
    private const string Invented = "an invented sentence nobody wrote";

    private static readonly ChunkAnalysisVerifier _verifier =
        new(new QuoteVerifier(Options.Create(new ReqMapperAgentsOptions())), NullLogger<ChunkAnalysisVerifier>.Instance);

    private static readonly RequirementsChunk _chunk = InMemoryDocumentSource.ChunkAt(1);

    private static string Real => InMemoryDocumentSource.TextOf(1);

    private static CapabilityFinding Capability(params string[] quotes) => new("Export", "Exports.", quotes);

    private static TechnologyFinding Technology(params string[] quotes) => new("PDF", TechnologyStance.Mandated, "Contract.", quotes);

    [Fact]
    public void A_finding_with_a_real_quote_is_kept()
    {
        ChunkFindings result = _verifier.Verify(new ChunkAnalysis([Capability(Real)], [Technology("as a PDF file")]), _chunk);

        result.Capabilities.ShouldHaveSingleItem().Quotes.ShouldBe([Real]);
        result.Technologies.ShouldHaveSingleItem();
        result.Position.ShouldBe(_chunk.Position);
    }

    [Fact]
    public void Dropping_findings_is_logged_with_the_document_id_and_not_the_file_name()
    {
        CapturingLogger<ChunkAnalysisVerifier> logger = new();
        ChunkAnalysisVerifier verifier = new(new QuoteVerifier(Options.Create(new ReqMapperAgentsOptions())), logger);

        verifier.Verify(new ChunkAnalysis([Capability(Invented)], []), _chunk);

        string message = logger.Entries.Single(entry => entry.Level == LogLevel.Information).Message;
        message.ShouldContain(_chunk.Location.DocumentId.ToString());
        message.ShouldNotContain(_chunk.Location.DocumentName);
    }

    [Fact]
    public void A_finding_left_without_a_verified_quote_is_dropped_not_kept_unverified()
    {
        ChunkFindings result = _verifier.Verify(new ChunkAnalysis([Capability(Invented)], [Technology(Invented)]), _chunk);

        result.Capabilities.ShouldBeEmpty();
        result.Technologies.ShouldBeEmpty();
    }

    [Fact]
    public void Only_the_verified_quotes_of_a_finding_stay_and_repeats_are_removed()
    {
        ChunkFindings result = _verifier.Verify(new ChunkAnalysis([Capability(Real, Invented, Real)], []), _chunk);

        result.Capabilities.ShouldHaveSingleItem().Quotes.ShouldBe([Real]);
    }

    private const string PageOneText = "Intro text about reporting.";
    private const string PageTwoText = "The platform must run on Azure.";
    private const string PageThreeText = "Data stays in the EU region.";

    private static SourceLocation Page(int page) => _chunk.Location with { PageNumber = page };

    private static RequirementsChunk MergedChunk(string separator = "\n\n", bool withSections = true)
    {
        string text = string.Join(separator, PageOneText, PageTwoText, PageThreeText);
        SectionStart[] sections =
        [
            new(0, Page(1)),
            new(PageOneText.Length + separator.Length, Page(2)),
            new(PageOneText.Length + separator.Length + PageTwoText.Length + separator.Length, Page(3)),
        ];

        return new RequirementsChunk(_chunk.Position, text, Page(1)) { Sections = withSections ? sections : [] };
    }

    private static SourceLocation LocationOf(ChunkFindings result, string quote) => result.QuoteLocations.Single(item => item.Quote == quote).Location;

    [Theory]
    [InlineData("Intro text about reporting.", 1)]
    [InlineData("The platform must run on Azure.", 2)]
    [InlineData("Data stays in the EU region.", 3)]
    public void A_quote_cites_the_page_of_the_section_it_is_in(string quote, int page)
    {
        ChunkFindings result = _verifier.Verify(new ChunkAnalysis([Capability(quote)], []), MergedChunk());

        LocationOf(result, quote).PageNumber.ShouldBe(page);
    }

    [Fact]
    public void A_quote_that_starts_exactly_at_a_section_boundary_cites_that_section()
    {
        RequirementsChunk chunk = MergedChunk(separator: " ");

        ChunkFindings result = _verifier.Verify(new ChunkAnalysis([Capability(PageTwoText)], []), chunk);

        chunk.Text.IndexOf(PageTwoText, StringComparison.Ordinal).ShouldBe(chunk.Sections[1].CharacterOffset);
        LocationOf(result, PageTwoText).PageNumber.ShouldBe(2);
    }

    [Fact]
    public void A_quote_that_starts_one_character_before_a_boundary_cites_the_earlier_section()
    {
        RequirementsChunk chunk = MergedChunk(separator: " ");

        ChunkFindings result = _verifier.Verify(new ChunkAnalysis([Capability("reporting. The platform must run")], []), chunk);

        LocationOf(result, "reporting. The platform must run").PageNumber.ShouldBe(1);
    }

    [Fact]
    public void A_quote_whose_white_space_differs_from_the_source_still_cites_the_right_section()
    {
        RequirementsChunk chunk = MergedChunk(separator: "\r\n   \r\n");

        ChunkFindings result = _verifier.Verify(new ChunkAnalysis([Capability("Data   stays\tin the\nEU region.")], []), chunk);

        LocationOf(result, PageThreeText).PageNumber.ShouldBe(3);
    }

    [Fact]
    public void Wrapped_lines_inside_the_text_before_a_section_do_not_shift_the_offset_mapping()
    {
        const string Wrapped = "Intro text\n   about   reporting.";
        string text = Wrapped + "\n\n" + PageTwoText;
        RequirementsChunk chunk = new(_chunk.Position, text, Page(1)) { Sections = [new(0, Page(1)), new(Wrapped.Length + 2, Page(2))] };

        ChunkFindings result = _verifier.Verify(new ChunkAnalysis([Capability(PageTwoText)], []), chunk);

        LocationOf(result, PageTwoText).PageNumber.ShouldBe(2);
    }

    [Fact]
    public void A_chunk_without_sections_cites_its_own_location()
    {
        RequirementsChunk chunk = MergedChunk(withSections: false);

        ChunkFindings result = _verifier.Verify(new ChunkAnalysis([Capability(PageThreeText)], []), chunk);

        LocationOf(result, PageThreeText).ShouldBe(chunk.Location);
    }

    [Fact]
    public void Sections_that_start_after_the_quote_are_ignored_and_the_chunk_location_is_the_fallback()
    {
        RequirementsChunk chunk = MergedChunk() with { Sections = [new(PageOneText.Length + 2, Page(2))] };

        ChunkFindings result = _verifier.Verify(new ChunkAnalysis([Capability(PageOneText)], []), chunk);

        LocationOf(result, PageOneText).ShouldBe(chunk.Location);
    }

    [Fact]
    public void A_finding_with_a_blank_name_is_dropped()
    {
        ChunkFindings result = _verifier.Verify(new ChunkAnalysis([new CapabilityFinding(" ", "Exports.", [Real])], []), _chunk);

        result.Capabilities.ShouldBeEmpty();
    }
}
