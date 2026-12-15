using DocumentFormat.OpenXml.Wordprocessing;
using Microsoft.Extensions.Logging.Abstractions;
using ReqMapper.Application.Contracts.Models.Documents;
using ReqMapper.Domain.Results;
using ReqMapper.Infrastructure.Documents;
using ReqMapper.Testing.Documents;

namespace ReqMapper.Infrastructure.Tests.Documents;

public sealed class OpenXmlWordPreviewReaderTests
{
    private const int MaxEntries = 10_000;
    private const int MaxElementCharacters = 4_000_000;
    private const long MaxPartBytes = 256 * 1024 * 1024;
    private const int MaxWordBlocks = 4;

    [Fact]
    public async Task Style_headings_become_heading_blocks_with_their_level()
    {
        byte[] docx = WordFixtures.Document([WordFixtures.Heading(1, "Billing"), WordFixtures.Heading(3, "Refunds")]);

        WordPreview preview = await ReadAsync(docx);

        preview.Blocks.ShouldBe(
        [
            new WordBlock(WordBlockKind.Heading, "Billing", 1, null, null, null),
            new WordBlock(WordBlockKind.Heading, "Refunds", 3, null, null, null),
        ]);
    }

    [Fact]
    public async Task An_outline_level_makes_a_heading_without_a_heading_style()
    {
        byte[] docx = WordFixtures.Document([WordFixtures.WithOutlineLevel(2, "Scope")]);

        WordPreview preview = await ReadAsync(docx);

        preview.Blocks.ShouldHaveSingleItem().ShouldBe(new WordBlock(WordBlockKind.Heading, "Scope", 2, null, null, null));
    }

    [Fact]
    public async Task A_heading_deeper_than_six_is_shown_as_level_six()
    {
        byte[] docx = WordFixtures.Document(
            [WordFixtures.StyledParagraph("Deep", "Very deep")], WordFixtures.OutlineStyle("Deep", 9));

        WordPreview preview = await ReadAsync(docx);

        preview.Blocks.ShouldHaveSingleItem().Level.ShouldBe(6);
    }

    [Fact]
    public async Task Body_paragraphs_keep_their_order_and_empty_ones_are_skipped()
    {
        byte[] docx = WordFixtures.Document([WordFixtures.Body("First"), WordFixtures.Body("  "), WordFixtures.Body("Second")]);

        WordPreview preview = await ReadAsync(docx);

        preview.Blocks.Select(block => (block.Kind, block.Text)).ShouldBe(
            [(WordBlockKind.Paragraph, "First"), (WordBlockKind.Paragraph, "Second")]);
    }

    [Fact]
    public async Task Bullet_and_numbered_lists_are_list_items_with_nesting_and_order()
    {
        byte[] docx = WordFixtures.DocumentWithLists(
            [
                WordFixtures.ListItem(numberId: 1, level: 0, "Bullet"),
                WordFixtures.ListItem(numberId: 2, level: 0, "One"),
                WordFixtures.ListItem(numberId: 2, level: 1, "One point one"),
            ],
            WordFixtures.ListDefinitions());

        WordPreview preview = await ReadAsync(docx);

        preview.Blocks.ShouldBe(
        [
            new WordBlock(WordBlockKind.ListItem, "Bullet", 0, false, null, null),
            new WordBlock(WordBlockKind.ListItem, "One", 0, true, null, null),
            new WordBlock(WordBlockKind.ListItem, "One point one", 1, true, null, null),
        ]);
    }

    [Fact]
    public async Task A_list_without_a_numbering_part_is_a_bullet_list()
    {
        byte[] docx = WordFixtures.Document([WordFixtures.ListItem(numberId: 2, level: 0, "Item")]);

        WordPreview preview = await ReadAsync(docx);

        preview.Blocks.ShouldHaveSingleItem().Ordered.ShouldBe(false);
    }

    [Fact]
    public async Task A_table_keeps_its_cells_and_knows_its_header_row()
    {
        byte[] docx = WordFixtures.Document([WordFixtures.TableWithHeader(["Role", "Hours"], ["Dev", "40"])]);

        WordPreview preview = await ReadAsync(docx);

        WordBlock table = preview.Blocks.ShouldHaveSingleItem();
        table.Kind.ShouldBe(WordBlockKind.Table);
        table.HasHeaderRow.ShouldBe(true);
        table.Rows.ShouldNotBeNull().Select(row => string.Join("|", row)).ShouldBe(["Role|Hours", "Dev|40"]);
    }

    [Fact]
    public async Task A_table_without_a_header_marker_has_no_header_row()
    {
        byte[] docx = WordFixtures.Document([WordFixtures.TableRow("A", "B")]);

        WordPreview preview = await ReadAsync(docx);

        preview.Blocks.ShouldHaveSingleItem().HasHeaderRow.ShouldBe(false);
    }

    [Fact]
    public async Task Paragraphs_and_tables_come_out_in_document_order()
    {
        byte[] docx = WordFixtures.Document(
            [WordFixtures.Body("Before"), WordFixtures.TableRow("Cell"), WordFixtures.Body("After")]);

        WordPreview preview = await ReadAsync(docx);

        preview.Blocks.Select(block => block.Kind).ShouldBe(
            [WordBlockKind.Paragraph, WordBlockKind.Table, WordBlockKind.Paragraph]);
    }

    [Fact]
    public async Task Exactly_the_cap_of_blocks_is_not_truncated()
    {
        byte[] docx = WordFixtures.Document(Paragraphs(MaxWordBlocks));

        WordPreview preview = await ReadAsync(docx);

        preview.Blocks.Count.ShouldBe(MaxWordBlocks);
        preview.IsTruncated.ShouldBeFalse();
    }

    [Fact]
    public async Task One_block_over_the_cap_is_cut_and_flagged()
    {
        byte[] docx = WordFixtures.Document(Paragraphs(MaxWordBlocks + 1));

        WordPreview preview = await ReadAsync(docx);

        preview.Blocks.Count.ShouldBe(MaxWordBlocks);
        preview.IsTruncated.ShouldBeTrue();
    }

    [Fact]
    public async Task Markup_in_text_stays_text()
    {
        byte[] docx = WordFixtures.Document([WordFixtures.Body("<script>alert(1)</script>")]);

        WordPreview preview = await ReadAsync(docx);

        preview.Blocks.ShouldHaveSingleItem().Text.ShouldBe("<script>alert(1)</script>");
    }

    [Fact]
    public async Task A_file_that_is_not_a_word_package_fails()
    {
        Result<WordPreview> result = await CreateReader(MaxPartBytes).ReadAsync(
            new MemoryStream("not a zip"u8.ToArray()), TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
    }

    [Fact]
    public async Task A_part_over_the_size_limit_fails_with_the_package_limit_error()
    {
        byte[] docx = WordFixtures.Document([WordFixtures.Body(new string('x', 2_000))]);

        Result<WordPreview> result = await CreateReader(maxPartBytes: 500).ReadAsync(
            new MemoryStream(docx), TestContext.Current.CancellationToken);

        result.Errors.ShouldHaveSingleItem().Code.ShouldBe("Documents.PackageLimitExceeded");
    }

    private static IEnumerable<Paragraph> Paragraphs(int count) =>
        Enumerable.Range(1, count).Select(number => WordFixtures.Body($"Paragraph {number}"));

    private static async Task<WordPreview> ReadAsync(byte[] docx)
    {
        Result<WordPreview> result = await CreateReader(MaxPartBytes).ReadAsync(
            new MemoryStream(docx), TestContext.Current.CancellationToken);

        return result.Value;
    }

    private static OpenXmlWordPreviewReader CreateReader(long maxPartBytes) =>
        new(
            new PackageLimits(MaxEntries, maxPartBytes, MaxElementCharacters),
            new DocumentPreviewLimits(MaxWordBlocks, MaxTextCharacters: 1_000),
            NullLogger<OpenXmlWordPreviewReader>.Instance);
}
