using System.Text;
using ReqMapper.Application.Contracts.Models.Documents;
using ReqMapper.Domain.Documents;
using ReqMapper.Domain.Results;
using ReqMapper.Infrastructure.Documents;
using ReqMapper.Infrastructure.Tests.TestData;

namespace ReqMapper.Infrastructure.Tests.Documents;

public sealed class PlainTextExtractorTests
{
    private const int LinesPerPart = 1_000;
    private readonly PlainTextExtractor _extractor = new();

    [Theory]
    [InlineData(ContentSignature.Text, ".txt", DocumentSource.Uploaded, true)]
    [InlineData(ContentSignature.NotUtf8Text, ".txt", DocumentSource.Uploaded, true)]
    [InlineData(ContentSignature.Text, ".md", DocumentSource.Uploaded, false)]
    [InlineData(ContentSignature.Text, "", DocumentSource.Uploaded, false)]
    [InlineData(ContentSignature.Text, ".txt", DocumentSource.Pasted, false)]
    [InlineData(ContentSignature.Pdf, ".txt", DocumentSource.Uploaded, false)]
    [InlineData(ContentSignature.Binary, ".txt", DocumentSource.Uploaded, false)]
    public void It_accepts_only_uploaded_txt_files_that_look_like_text(
        ContentSignature signature, string extension, DocumentSource source, bool expected) =>
        _extractor.CanExtract(new ExtractionCandidate(signature, extension, source)).ShouldBe(expected);

    [Fact]
    public async Task Lines_are_numbered_from_one_whatever_the_line_ending()
    {
        var results = await ExtractedText.ReadAsync(_extractor, ExtractedText.Utf8("one\r\ntwo\nthree"), TestContext.Current.CancellationToken);

        ExtractedText.LinesOf(results).ShouldBe(
        [
            new ExtractedLine(1, "one", null),
            new ExtractedLine(2, "two", null),
            new ExtractedLine(3, "three", null),
        ]);
    }

    [Fact]
    public async Task A_utf8_byte_order_mark_is_not_part_of_the_first_line()
    {
        byte[] bytes = [.. Encoding.UTF8.GetPreamble(), .. ExtractedText.Utf8("Billing")];

        var results = await ExtractedText.ReadAsync(_extractor, bytes, TestContext.Current.CancellationToken);

        ExtractedText.LinesOf(results).Single().Text.ShouldBe("Billing");
    }

    [Fact]
    public async Task Lines_starting_with_a_hash_stay_body_text()
    {
        var results = await ExtractedText.ReadAsync(_extractor, ExtractedText.Utf8("# not a heading"), TestContext.Current.CancellationToken);

        ExtractedText.LinesOf(results).Single().ShouldBe(new ExtractedLine(1, "# not a heading", null));
    }

    [Fact]
    public async Task Non_ascii_text_is_kept()
    {
        var results = await ExtractedText.ReadAsync(_extractor, ExtractedText.Utf8("Zahlungsübersicht – 日本語"), TestContext.Current.CancellationToken);

        ExtractedText.LinesOf(results).Single().Text.ShouldBe("Zahlungsübersicht – 日本語");
    }

    [Fact]
    public async Task Latin1_bytes_fail_with_the_save_as_utf8_reason()
    {
        byte[] latin1 = Encoding.Latin1.GetBytes("Café");

        var results = await ExtractedText.ReadAsync(_extractor, latin1, TestContext.Current.CancellationToken);

        AssertNotUtf8(results);
    }

    [Fact]
    public async Task A_utf16_file_fails_with_the_save_as_utf8_reason()
    {
        byte[] utf16 = [.. Encoding.Unicode.GetPreamble(), .. Encoding.Unicode.GetBytes("Billing")];

        var results = await ExtractedText.ReadAsync(_extractor, utf16, TestContext.Current.CancellationToken);

        AssertNotUtf8(results);
    }

    [Fact]
    public async Task A_file_cut_inside_a_multi_byte_character_fails_with_the_save_as_utf8_reason()
    {
        byte[] cut = [.. ExtractedText.Utf8("Billing "), 0xE2, 0x82];

        var results = await ExtractedText.ReadAsync(_extractor, cut, TestContext.Current.CancellationToken);

        AssertNotUtf8(results);
    }

    [Fact]
    public async Task An_empty_file_gives_no_parts()
    {
        var results = await ExtractedText.ReadAsync(_extractor, [], TestContext.Current.CancellationToken);

        results.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_long_file_is_read_in_parts_with_a_rising_percent_ending_at_100()
    {
        string text = string.Join('\n', Enumerable.Range(1, (3 * LinesPerPart) + 500).Select(number => $"line {number}"));

        var results = await ExtractedText.ReadAsync(_extractor, ExtractedText.Utf8(text), TestContext.Current.CancellationToken);

        List<ExtractedPart> parts = [.. results.Select(result => result.Value)];
        parts.Count.ShouldBe(4);
        parts.Select(part => part.Lines.Count).ShouldBe([LinesPerPart, LinesPerPart, LinesPerPart, 500]);
        parts[3].Lines[^1].Number.ShouldBe((3 * LinesPerPart) + 500);
        List<int> percents = [.. parts.Select(part => part.PercentComplete.GetValueOrDefault())];
        percents.ShouldBe([.. percents.Order()]);
        percents[^1].ShouldBe(100);
    }

    [Fact]
    public async Task A_stream_that_cannot_seek_reports_no_percent()
    {
        await using var stream = new NonSeekableStream(ExtractedText.Utf8("one\ntwo"));

        var results = await ExtractedText.ReadAsync(_extractor, stream, TestContext.Current.CancellationToken);

        results.Single().Value.PercentComplete.ShouldBeNull();
    }

    private static void AssertNotUtf8(IReadOnlyList<Result<ExtractedPart>> results)
    {
        results[^1].IsFailure.ShouldBeTrue();
        results[^1].Errors[0].Code.ShouldBe(DocumentErrors.NotUtf8Text.Code);
    }

    private sealed class NonSeekableStream(byte[] bytes) : MemoryStream(bytes)
    {
        public override bool CanSeek => false;
    }
}
