using Microsoft.Extensions.Logging.Abstractions;
using ReqMapper.Application.Contracts.Models.Documents;
using ReqMapper.Domain.Documents;
using ReqMapper.Domain.Results;
using ReqMapper.Infrastructure.Documents;
using ReqMapper.Infrastructure.Tests.TestData;
using ReqMapper.Testing.Documents;

namespace ReqMapper.Infrastructure.Tests.Documents;

public sealed class PowerPointExtractorTests
{
    private const int MaxEntries = 10_000;
    private const int MaxElementCharacters = 4_000_000;
    private const long MaxPartBytes = 256 * 1024 * 1024;

    private readonly PowerPointExtractor _extractor = Create(MaxPartBytes, MaxElementCharacters);

    [Theory]
    [InlineData(ContentSignature.PowerPointPresentation, ".pptx", true)]
    [InlineData(ContentSignature.PowerPointPresentation, ".docx", true)]
    [InlineData(ContentSignature.PowerPointPresentation, "", true)]
    [InlineData(ContentSignature.WordDocument, ".pptx", false)]
    [InlineData(ContentSignature.ZipPackage, ".pptx", false)]
    [InlineData(ContentSignature.Text, ".pptx", false)]
    public void The_content_decides_not_the_extension(ContentSignature signature, string extension, bool expected) =>
        _extractor.CanExtract(new ExtractionCandidate(signature, extension, DocumentSource.Uploaded)).ShouldBe(expected);

    [Fact]
    public void It_reports_the_pptx_format_and_extension()
    {
        _extractor.Format.ShouldBe(Domain.Documents.DocumentFormat.Pptx);
        _extractor.AcceptedExtensions.ShouldBe([".pptx"]);
    }

    [Fact]
    public async Task Each_slide_is_one_part_with_its_slide_number_and_the_title_is_a_heading()
    {
        byte[] pptx = PowerPointFixtures.Presentation(
            new SlideSpec("Login", "Users sign in.", "Sessions expire."),
            new SlideSpec("Billing", "Invoices are monthly."));

        IReadOnlyList<Result<ExtractedPart>> results = await ReadAsync(pptx);

        results.Select(result => result.Value.SlideNumber).ShouldBe([1, 2]);
        results.ShouldAllBe(result => result.Value.PageNumber == null);
        ExtractedText.LinesOf(results).ShouldBe(
        [
            new ExtractedLine(1, "Login", 1),
            new ExtractedLine(2, "Users sign in.", null),
            new ExtractedLine(3, "Sessions expire.", null),
            new ExtractedLine(4, "Billing", 1),
            new ExtractedLine(5, "Invoices are monthly.", null),
        ]);
    }

    [Fact]
    public async Task Slides_follow_the_slide_list_not_the_order_they_are_stored_in()
    {
        SlideSpec[] stored = [new SlideSpec("Stored first"), new SlideSpec("Stored second"), new SlideSpec("Stored third")];
        byte[] pptx = PowerPointFixtures.Presentation(stored, displayOrder: [2, 0, 1]);

        IReadOnlyList<Result<ExtractedPart>> results = await ReadAsync(pptx);

        results.Select(result => result.Value.SlideNumber).ShouldBe([1, 2, 3]);
        results.Select(result => result.Value.Lines.Single().Text).ShouldBe(["Stored third", "Stored first", "Stored second"]);
    }

    [Fact]
    public async Task A_slide_without_text_makes_no_part_and_the_others_keep_their_numbers()
    {
        byte[] pptx = PowerPointFixtures.Presentation(new SlideSpec("One"), new SlideSpec(null), new SlideSpec("Three"));

        IReadOnlyList<Result<ExtractedPart>> results = await ReadAsync(pptx);

        results.Select(result => result.Value.SlideNumber).ShouldBe([1, 3]);
    }

    [Fact]
    public async Task The_percent_is_the_slide_number_over_the_slide_count()
    {
        byte[] pptx = PowerPointFixtures.Presentation(new SlideSpec("A"), new SlideSpec("B"), new SlideSpec("C"), new SlideSpec("D"));

        IReadOnlyList<Result<ExtractedPart>> results = await ReadAsync(pptx);

        results.Select(result => result.Value.PercentComplete).ShouldBe([25, 50, 75, 100]);
    }

    [Fact]
    public async Task A_presentation_without_slides_gives_no_parts()
    {
        IReadOnlyList<Result<ExtractedPart>> results = await ReadAsync(PowerPointFixtures.Presentation());

        results.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_slide_over_the_size_cap_fails_with_the_package_limit_reason()
    {
        string[] lines = [.. Enumerable.Range(1, 300).Select(number => $"Requirement {number}.")];
        byte[] pptx = PowerPointFixtures.Presentation(new SlideSpec("Big", lines));
        PowerPointExtractor smallCap = Create(maxPartBytes: 2_000, MaxElementCharacters);

        IReadOnlyList<Result<ExtractedPart>> results = await ExtractedText.ReadAsync(smallCap, pptx, TestContext.Current.CancellationToken);

        results[^1].Errors.ShouldHaveSingleItem().Code.ShouldBe("Documents.PackageLimitExceeded");
    }

    [Fact]
    public async Task A_file_that_is_not_a_package_fails_as_damaged()
    {
        IReadOnlyList<Result<ExtractedPart>> results = await ReadAsync("PK this is not a zip file at all"u8.ToArray());

        results.ShouldHaveSingleItem().Errors.ShouldHaveSingleItem().Code.ShouldBe("Documents.DamagedFile");
    }

    [Fact]
    public async Task Cancellation_stops_the_reading_between_slides()
    {
        using var cancellation = new CancellationTokenSource();
        byte[] pptx = PowerPointFixtures.Presentation(new SlideSpec("A"), new SlideSpec("B"), new SlideSpec("C"));
        using var stream = new MemoryStream(pptx);

        await Should.ThrowAsync<OperationCanceledException>(async () =>
        {
            await foreach (Result<ExtractedPart> _ in _extractor.ExtractAsync(stream, cancellation.Token))
            {
                await cancellation.CancelAsync();
            }
        });
    }

    private static PowerPointExtractor Create(long maxPartBytes, int maxElementCharacters) =>
        new(new PackageLimits(MaxEntries, maxPartBytes, maxElementCharacters), NullLogger<PowerPointExtractor>.Instance);

    private async Task<IReadOnlyList<Result<ExtractedPart>>> ReadAsync(byte[] pptx) =>
        await ExtractedText.ReadAsync(_extractor, pptx, TestContext.Current.CancellationToken);
}
