using System.Text;
using ReqMapper.Application.Contracts.Models.Documents;
using ReqMapper.Domain.Documents;
using ReqMapper.Domain.Results;
using ReqMapper.Infrastructure.Documents;
using ReqMapper.Infrastructure.Tests.TestData;

namespace ReqMapper.Infrastructure.Tests.Documents;

public sealed class MarkdownExtractorTests
{
    private const int LinesPerPart = 1_000;
    private readonly MarkdownExtractor _extractor = new();

    [Theory]
    [InlineData(ContentSignature.Text, ".md", DocumentSource.Uploaded, true)]
    [InlineData(ContentSignature.Text, ".markdown", DocumentSource.Uploaded, true)]
    [InlineData(ContentSignature.NotUtf8Text, ".md", DocumentSource.Uploaded, true)]
    [InlineData(ContentSignature.Text, "", DocumentSource.Pasted, true)]
    [InlineData(ContentSignature.NotUtf8Text, "", DocumentSource.Pasted, true)]
    [InlineData(ContentSignature.Text, ".txt", DocumentSource.Uploaded, false)]
    [InlineData(ContentSignature.Text, "", DocumentSource.Uploaded, false)]
    [InlineData(ContentSignature.Pdf, ".md", DocumentSource.Uploaded, false)]
    [InlineData(ContentSignature.Binary, "", DocumentSource.Pasted, false)]
    public void It_accepts_markdown_files_and_pasted_text_that_look_like_text(
        ContentSignature signature, string extension, DocumentSource source, bool expected) =>
        _extractor.CanExtract(new ExtractionCandidate(signature, extension, source)).ShouldBe(expected);

    [Fact]
    public async Task A_heading_line_carries_its_title_without_the_marks_and_its_level()
    {
        var lines = await LinesAsync("# Billing\n## Invoices\n###### Deep\nBody text");

        lines.ShouldBe(
        [
            new ExtractedLine(1, "Billing", 1),
            new ExtractedLine(2, "Invoices", 2),
            new ExtractedLine(3, "Deep", 6),
            new ExtractedLine(4, "Body text", null),
        ]);
    }

    [Theory]
    [InlineData("####### seven marks")]
    [InlineData("#NoSpace")]
    [InlineData("    # indented four spaces")]
    [InlineData("Uses C# and F#")]
    public async Task These_lines_are_body_text_not_headings(string line)
    {
        var lines = await LinesAsync(line);

        lines.ShouldBe([new ExtractedLine(1, line, null)]);
    }

    [Theory]
    [InlineData("   # Three spaces", "Three spaces")]
    [InlineData("#\tTab after the mark", "Tab after the mark")]
    [InlineData("## C#", "C#")]
    [InlineData("## Title ##", "Title")]
    [InlineData("## Title #", "Title")]
    public async Task These_lines_are_headings(string line, string title)
    {
        var lines = await LinesAsync(line);

        lines.Single().Text.ShouldBe(title);
        lines.Single().HeadingLevel.ShouldNotBeNull();
    }

    [Fact]
    public async Task A_bare_hash_is_an_empty_heading()
    {
        var lines = await LinesAsync("#");

        lines.ShouldBe([new ExtractedLine(1, string.Empty, 1)]);
    }

    [Fact]
    public async Task Hash_lines_inside_a_fenced_code_block_are_not_headings()
    {
        var lines = await LinesAsync("# Real\n```bash\n# a comment\n```\n# Real again");

        lines.Select(line => line.HeadingLevel).ShouldBe([1, null, null, null, 1]);
    }

    [Fact]
    public async Task A_tilde_fence_needs_a_closing_fence_at_least_as_long_with_the_same_character()
    {
        var lines = await LinesAsync("~~~~\n# inside\n~~~\n# still inside\n~~~~\n# outside");

        lines.Select(line => line.HeadingLevel).ShouldBe([null, null, null, null, null, 1]);
    }

    [Fact]
    public async Task A_backtick_fence_is_not_closed_by_tildes()
    {
        var lines = await LinesAsync("```\n~~~\n# inside\n```\n# outside");

        lines.Select(line => line.HeadingLevel).ShouldBe([null, null, null, null, 1]);
    }

    [Fact]
    public async Task An_unclosed_fence_runs_to_the_end_of_the_file()
    {
        var lines = await LinesAsync("```\n# one\n# two");

        lines.Select(line => line.HeadingLevel).ShouldBe([null, null, null]);
    }

    [Fact]
    public async Task Triple_backticks_inside_a_line_do_not_open_a_fence()
    {
        var lines = await LinesAsync("Use ```code``` inline\n# Heading");

        lines.Select(line => line.HeadingLevel).ShouldBe([null, 1]);
    }

    [Fact]
    public async Task Lines_are_numbered_from_one_with_crlf_endings_and_a_byte_order_mark()
    {
        byte[] bytes = [.. Encoding.UTF8.GetPreamble(), .. ExtractedText.Utf8("# Billing\r\nBody\r\n")];

        var results = await ExtractedText.ReadAsync(_extractor, bytes, TestContext.Current.CancellationToken);

        ExtractedText.LinesOf(results).ShouldBe(
        [
            new ExtractedLine(1, "Billing", 1),
            new ExtractedLine(2, "Body", null),
        ]);
    }

    [Fact]
    public async Task A_fence_open_at_the_end_of_a_part_still_protects_the_next_part()
    {
        string text = "```\n" + string.Join('\n', Enumerable.Range(1, LinesPerPart + 5).Select(_ => "# comment"));

        var results = await ExtractedText.ReadAsync(_extractor, ExtractedText.Utf8(text), TestContext.Current.CancellationToken);

        results.Count.ShouldBeGreaterThan(1);
        ExtractedText.LinesOf(results).ShouldAllBe(line => line.HeadingLevel == null);
    }

    [Fact]
    public async Task Invalid_utf8_fails_with_the_save_as_utf8_reason()
    {
        byte[] bytes = [.. ExtractedText.Utf8("# Billing\n"), 0xFF, 0xFE, 0x41];

        var results = await ExtractedText.ReadAsync(_extractor, bytes, TestContext.Current.CancellationToken);

        Result<ExtractedPart> last = results[^1];
        last.IsFailure.ShouldBeTrue();
        last.Errors[0].Code.ShouldBe(DocumentErrors.NotUtf8Text.Code);
    }

    private async Task<IReadOnlyList<ExtractedLine>> LinesAsync(string markdown) =>
        ExtractedText.LinesOf(await ExtractedText.ReadAsync(_extractor, ExtractedText.Utf8(markdown), TestContext.Current.CancellationToken));
}
