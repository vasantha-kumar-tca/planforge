using Microsoft.Extensions.Logging.Abstractions;
using ReqMapper.Application.Contracts.Models.Documents;
using ReqMapper.Domain.Documents;
using ReqMapper.Domain.Results;
using ReqMapper.Infrastructure.Documents;
using ReqMapper.Infrastructure.Tests.TestData;
using ReqMapper.Testing.Documents;

namespace ReqMapper.Infrastructure.Tests.Documents;

public sealed class WordDocumentExtractorTests
{
    private const int MaxEntries = 10_000;
    private const int MaxElementCharacters = 4_000_000;
    private const long MaxPartBytes = 256 * 1024 * 1024;

    private readonly WordDocumentExtractor _extractor = Create(MaxPartBytes, MaxElementCharacters);

    [Theory]
    [InlineData(ContentSignature.WordDocument, ".docx", true)]
    [InlineData(ContentSignature.WordDocument, ".pptx", true)]
    [InlineData(ContentSignature.WordDocument, "", true)]
    [InlineData(ContentSignature.PowerPointPresentation, ".docx", false)]
    [InlineData(ContentSignature.ZipPackage, ".docx", false)]
    [InlineData(ContentSignature.Text, ".docx", false)]
    public void The_content_decides_not_the_extension(ContentSignature signature, string extension, bool expected) =>
        _extractor.CanExtract(new ExtractionCandidate(signature, extension, DocumentSource.Uploaded)).ShouldBe(expected);

    [Fact]
    public void It_reports_the_docx_format_and_extension()
    {
        _extractor.Format.ShouldBe(Domain.Documents.DocumentFormat.Docx);
        _extractor.AcceptedExtensions.ShouldBe([".docx"]);
    }

    [Fact]
    public async Task Heading_styles_give_heading_levels_and_body_paragraphs_none()
    {
        byte[] docx = WordFixtures.Document(
        [
            WordFixtures.Heading(1, "Billing"),
            WordFixtures.Body("Invoices are monthly."),
            WordFixtures.Heading(2, "Refunds"),
            WordFixtures.Body("Refunds take five days."),
        ]);

        IReadOnlyList<ExtractedLine> lines = ExtractedText.LinesOf(await ReadAsync(docx));

        lines.ShouldBe(
        [
            new ExtractedLine(1, "Billing", 1),
            new ExtractedLine(2, "Invoices are monthly.", null),
            new ExtractedLine(3, "Refunds", 2),
            new ExtractedLine(4, "Refunds take five days.", null),
        ]);
    }

    [Fact]
    public async Task A_paragraph_with_its_own_outline_level_is_a_heading()
    {
        byte[] docx = WordFixtures.Document([WordFixtures.WithOutlineLevel(3, "Edge cases")]);

        IReadOnlyList<ExtractedLine> lines = ExtractedText.LinesOf(await ReadAsync(docx));

        lines.ShouldBe([new ExtractedLine(1, "Edge cases", 3)]);
    }

    [Fact]
    public async Task A_style_with_an_outline_level_and_an_ordinary_name_marks_a_heading()
    {
        byte[] docx = WordFixtures.Document(
            [WordFixtures.StyledParagraph("Chapter", "Overview")], WordFixtures.OutlineStyle("Chapter", level: 1));

        IReadOnlyList<ExtractedLine> lines = ExtractedText.LinesOf(await ReadAsync(docx));

        lines.ShouldBe([new ExtractedLine(1, "Overview", 1)]);
    }

    [Fact]
    public async Task A_localised_heading_style_is_a_heading_through_its_built_in_name()
    {
        byte[] docx = WordFixtures.Document(
            [WordFixtures.StyledParagraph("berschrift1", "Anforderungen")], WordFixtures.HeadingStyle("berschrift1", "heading 1"));

        IReadOnlyList<ExtractedLine> lines = ExtractedText.LinesOf(await ReadAsync(docx));

        lines.ShouldBe([new ExtractedLine(1, "Anforderungen", 1)]);
    }

    [Fact]
    public async Task Text_in_table_cells_is_read_in_document_order()
    {
        byte[] docx = WordFixtures.Document(
            [WordFixtures.Body("Before"), WordFixtures.TableRow("Role", "Hours"), WordFixtures.Body("After")]);

        IReadOnlyList<ExtractedLine> lines = ExtractedText.LinesOf(await ReadAsync(docx));

        lines.Select(line => line.Text).ShouldBe(["Before", "Role", "Hours", "After"]);
    }

    [Fact]
    public async Task A_tab_is_kept_and_empty_paragraphs_are_left_out()
    {
        byte[] docx = WordFixtures.Document([WordFixtures.WithTab("Name", "Owner"), WordFixtures.Body("   "), WordFixtures.Body("Last")]);

        IReadOnlyList<ExtractedLine> lines = ExtractedText.LinesOf(await ReadAsync(docx));

        lines.ShouldBe([new ExtractedLine(1, "Name\tOwner", null), new ExtractedLine(2, "Last", null)]);
    }

    [Fact]
    public async Task Parts_hold_a_thousand_lines_with_no_page_or_slide_and_a_percent_that_ends_at_one_hundred()
    {
        byte[] docx = WordFixtures.Document(Enumerable.Range(1, 2_500).Select(number => WordFixtures.Body($"Requirement {number}.")));

        IReadOnlyList<Result<ExtractedPart>> results = await ReadAsync(docx);

        results.Select(result => result.Value.Lines.Count).ShouldBe([1_000, 1_000, 500]);
        results.ShouldAllBe(result => result.Value.PageNumber == null && result.Value.SlideNumber == null);
        int?[] percents = [.. results.Select(result => result.Value.PercentComplete)];
        percents.ShouldAllBe(percent => percent >= 0 && percent <= 100);
        percents.ShouldBe([.. percents.Order()]);
        percents[^1].ShouldBe(100);
    }

    [Fact]
    public async Task A_main_part_over_the_size_cap_fails_with_the_package_limit_reason()
    {
        byte[] docx = WordFixtures.Document(Enumerable.Range(1, 500).Select(number => WordFixtures.Body($"Requirement {number}.")));
        WordDocumentExtractor smallCap = Create(maxPartBytes: 2_000, MaxElementCharacters);

        IReadOnlyList<Result<ExtractedPart>> results = await ExtractedText.ReadAsync(smallCap, docx, TestContext.Current.CancellationToken);

        results[^1].Errors.ShouldHaveSingleItem().Code.ShouldBe("Documents.PackageLimitExceeded");
    }

    [Fact]
    public async Task A_file_that_is_not_a_package_fails_as_damaged()
    {
        IReadOnlyList<Result<ExtractedPart>> results = await ReadAsync("PK this is not a zip file at all"u8.ToArray());

        results.ShouldHaveSingleItem().Errors.ShouldHaveSingleItem().Code.ShouldBe("Documents.DamagedFile");
    }

    [Fact]
    public async Task A_truncated_docx_fails_as_damaged()
    {
        byte[] docx = WordFixtures.Document([WordFixtures.Body("Hello")]);

        IReadOnlyList<Result<ExtractedPart>> results = await ReadAsync(docx[..(docx.Length / 2)]);

        results.ShouldHaveSingleItem().Errors.ShouldHaveSingleItem().Code.ShouldBe("Documents.DamagedFile");
    }

    [Fact]
    public async Task Cancellation_stops_the_reading_between_parts()
    {
        using var cancellation = new CancellationTokenSource();
        byte[] docx = WordFixtures.Document(Enumerable.Range(1, 2_500).Select(number => WordFixtures.Body($"Requirement {number}.")));
        using var stream = new MemoryStream(docx);

        await Should.ThrowAsync<OperationCanceledException>(async () =>
        {
            await foreach (Result<ExtractedPart> _ in _extractor.ExtractAsync(stream, cancellation.Token))
            {
                await cancellation.CancelAsync();
            }
        });
    }

    private static WordDocumentExtractor Create(long maxPartBytes, int maxElementCharacters) =>
        new(new PackageLimits(MaxEntries, maxPartBytes, maxElementCharacters), NullLogger<WordDocumentExtractor>.Instance);

    private async Task<IReadOnlyList<Result<ExtractedPart>>> ReadAsync(byte[] docx) =>
        await ExtractedText.ReadAsync(_extractor, docx, TestContext.Current.CancellationToken);
}
