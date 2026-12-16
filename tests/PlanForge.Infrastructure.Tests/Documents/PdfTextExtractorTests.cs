using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PlanForge.Application.Contracts.Models.Documents;
using PlanForge.Domain.Documents;
using PlanForge.Domain.Results;
using PlanForge.Infrastructure.Documents;
using PlanForge.Infrastructure.Tests.TestData;
using PlanForge.Testing.Documents;

namespace PlanForge.Infrastructure.Tests.Documents;

public sealed class PdfTextExtractorTests
{
    private const int MinCharactersPerPage = 40;

    private const string FirstPage = "Users sign in with a password.\nThe session ends after thirty minutes.";
    private const string SecondPage = "Invoices are created monthly for every customer account.";
    private const string ThirdPage = "Reports are exported as spreadsheets on request.";

    private readonly PdfTextExtractor _extractor = new(
        Options.Create(new IngestionOptions { MinPdfCharactersPerPage = MinCharactersPerPage }),
        NullLogger<PdfTextExtractor>.Instance);

    [Theory]
    [InlineData(ContentSignature.Pdf, ".pdf", true)]
    [InlineData(ContentSignature.Pdf, ".txt", true)]
    [InlineData(ContentSignature.Pdf, "", true)]
    [InlineData(ContentSignature.Text, ".pdf", false)]
    [InlineData(ContentSignature.WordDocument, ".pdf", false)]
    [InlineData(ContentSignature.Binary, ".pdf", false)]
    public void The_content_decides_not_the_extension(ContentSignature signature, string extension, bool expected) =>
        _extractor.CanExtract(new ExtractionCandidate(signature, extension, DocumentSource.Uploaded)).ShouldBe(expected);

    [Fact]
    public void It_reports_the_pdf_format_and_extension()
    {
        _extractor.Format.ShouldBe(Domain.Documents.DocumentFormat.Pdf);
        _extractor.AcceptedExtensions.ShouldBe([".pdf"]);
    }

    [Fact]
    public async Task Each_page_is_one_part_with_its_page_number()
    {
        IReadOnlyList<Result<ExtractedPart>> results = await ReadAsync(PdfFixtures.WithTextPages(FirstPage, SecondPage, ThirdPage));

        results.ShouldAllBe(result => result.IsSuccess);
        results.Select(result => result.Value.PageNumber).ShouldBe([1, 2, 3]);
        results.ShouldAllBe(result => result.Value.SlideNumber == null);
        results[0].Value.Lines.Select(line => line.Text).ShouldBe(["Users sign in with a password.", "The session ends after thirty minutes."]);
        results[1].Value.Lines.Select(line => line.Text).ShouldBe([SecondPage]);
    }

    [Fact]
    public async Task Line_numbers_run_on_across_pages_and_no_line_is_a_heading()
    {
        IReadOnlyList<Result<ExtractedPart>> results = await ReadAsync(PdfFixtures.WithTextPages(FirstPage, SecondPage, ThirdPage));

        IReadOnlyList<ExtractedLine> lines = ExtractedText.LinesOf(results);

        lines.Select(line => line.Number).ShouldBe([1, 2, 3, 4]);
        lines.ShouldAllBe(line => line.HeadingLevel == null);
    }

    [Fact]
    public async Task The_percent_rises_page_by_page_to_one_hundred()
    {
        IReadOnlyList<Result<ExtractedPart>> results = await ReadAsync(PdfFixtures.WithTextPages(FirstPage, SecondPage, ThirdPage, SecondPage));

        results.Select(result => result.Value.PercentComplete).ShouldBe([25, 50, 75, 100]);
    }

    [Fact]
    public async Task A_page_without_text_is_skipped_and_the_others_keep_their_numbers()
    {
        IReadOnlyList<Result<ExtractedPart>> results = await ReadAsync(PdfFixtures.WithTextPages(FirstPage, string.Empty, new string('a', 3 * MinCharactersPerPage)));

        results.Select(result => result.Value.PageNumber).ShouldBe([1, 3]);
    }

    [Fact]
    public async Task A_pdf_that_needs_a_password_fails_as_encrypted()
    {
        IReadOnlyList<Result<ExtractedPart>> results = await ReadAsync(PdfFixtures.EncryptedWithUserPassword());

        results.ShouldHaveSingleItem().Errors.ShouldHaveSingleItem().Code.ShouldBe("Documents.EncryptedPdf");
    }

    [Fact]
    public async Task A_pdf_with_only_an_owner_password_is_read()
    {
        IReadOnlyList<Result<ExtractedPart>> results = await ReadAsync(PdfFixtures.EncryptedWithOwnerPasswordOnly());

        results.ShouldHaveSingleItem().Value.Lines.Select(line => line.Text).ShouldBe([PdfFixtures.EncryptedFixtureText]);
    }

    [Fact]
    public async Task A_pdf_of_images_only_fails_as_scanned_after_its_last_page()
    {
        IReadOnlyList<Result<ExtractedPart>> results = await ReadAsync(PdfFixtures.WithImageOnlyPages(3));

        results.ShouldHaveSingleItem().Errors.ShouldHaveSingleItem().Code.ShouldBe("Documents.ScannedPdf");
    }

    [Fact]
    public async Task A_scan_with_a_page_number_on_each_page_still_fails_as_scanned()
    {
        IReadOnlyList<Result<ExtractedPart>> results = await ReadAsync(PdfFixtures.WithTextPages("1", "2", "3"));

        results[^1].Errors.ShouldHaveSingleItem().Code.ShouldBe("Documents.ScannedPdf");
    }

    [Fact]
    public async Task Pages_are_still_delivered_before_the_scanned_verdict()
    {
        IReadOnlyList<Result<ExtractedPart>> results = await ReadAsync(PdfFixtures.WithTextPages("7", "8"));

        results.Count(result => result.IsSuccess).ShouldBe(2);
        results.Count(result => result.IsFailure).ShouldBe(1);
    }

    [Fact]
    public async Task An_average_exactly_at_the_minimum_is_a_text_pdf()
    {
        string pageWithMinimum = new('a', MinCharactersPerPage);

        IReadOnlyList<Result<ExtractedPart>> results = await ReadAsync(PdfFixtures.WithTextPages(pageWithMinimum, pageWithMinimum));

        results.ShouldAllBe(result => result.IsSuccess);
    }

    [Fact]
    public async Task A_pdf_that_is_not_a_pdf_fails_as_damaged()
    {
        IReadOnlyList<Result<ExtractedPart>> results = await ReadAsync("%PDF-1.7 this is not a real file"u8.ToArray());

        results.ShouldHaveSingleItem().Errors.ShouldHaveSingleItem().Code.ShouldBe("Documents.DamagedFile");
    }

    [Fact]
    public async Task A_truncated_pdf_fails_as_damaged()
    {
        byte[] pdf = PdfFixtures.WithTextPages(FirstPage, SecondPage);

        IReadOnlyList<Result<ExtractedPart>> results = await ReadAsync(pdf[..(pdf.Length / 2)]);

        results.ShouldHaveSingleItem().Errors.ShouldHaveSingleItem().Code.ShouldBe("Documents.DamagedFile");
    }

    [Fact]
    public async Task Cancellation_stops_the_reading_between_pages()
    {
        using var cancellation = new CancellationTokenSource();
        using var stream = new MemoryStream(PdfFixtures.WithTextPages(FirstPage, SecondPage, ThirdPage));

        await Should.ThrowAsync<OperationCanceledException>(async () =>
        {
            await foreach (Result<ExtractedPart> _ in _extractor.ExtractAsync(stream, cancellation.Token))
            {
                await cancellation.CancelAsync();
            }
        });
    }

    private async Task<IReadOnlyList<Result<ExtractedPart>>> ReadAsync(byte[] pdf) =>
        await ExtractedText.ReadAsync(_extractor, pdf, TestContext.Current.CancellationToken);
}
