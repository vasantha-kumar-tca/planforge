using PlanForge.Domain.Documents;
using PlanForge.Domain.Tests.TestData;

namespace PlanForge.Domain.Tests.Documents;

public sealed class DocumentChunkTests
{
    private static readonly SourceLocation _location = new("Billing", 3, 9);

    [Fact]
    public void A_chunk_carries_document_position_owner_text_and_location()
    {
        var documentId = DocumentId.New();

        DocumentChunk chunk = DocumentChunk.Create(documentId, 4, DocumentBuilder.Owner, "Invoices are monthly.", _location);

        chunk.DocumentId.ShouldBe(documentId);
        chunk.Index.ShouldBe(4);
        chunk.OwnerId.ShouldBe(DocumentBuilder.Owner);
        chunk.Text.ShouldBe("Invoices are monthly.");
        chunk.Location.ShouldBe(_location);
    }

    [Fact]
    public void The_first_chunk_has_index_zero()
    {
        DocumentChunk.Create(DocumentId.New(), 0, DocumentBuilder.Owner, "text", _location).Index.ShouldBe(0);
    }

    [Fact]
    public void A_negative_index_is_a_programmer_error()
    {
        Should.Throw<ArgumentOutOfRangeException>(
            () => DocumentChunk.Create(DocumentId.New(), -1, DocumentBuilder.Owner, "text", _location));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void A_chunk_without_text_is_a_programmer_error(string text)
    {
        Should.Throw<ArgumentException>(
            () => DocumentChunk.Create(DocumentId.New(), 0, DocumentBuilder.Owner, text, _location));
    }

    [Fact]
    public void A_chunk_without_an_owner_is_a_programmer_error()
    {
        Should.Throw<ArgumentException>(
            () => DocumentChunk.Create(DocumentId.New(), 0, default, "text", _location));
    }

    [Fact]
    public void A_chunk_without_a_location_is_a_programmer_error()
    {
        Should.Throw<ArgumentNullException>(
            () => DocumentChunk.Create(DocumentId.New(), 0, DocumentBuilder.Owner, "text", null!));
    }

    [Fact]
    public void Sections_are_kept_in_order_with_their_own_locations()
    {
        ChunkSection[] sections = [new(0, new SourceLocation(null, 1, 1, 1)), new(9, new SourceLocation(null, 1, 1, 2))];

        DocumentChunk chunk = DocumentChunk.Create(DocumentId.New(), 0, DocumentBuilder.Owner, "Page one\nPage two", _location, sections);

        chunk.Sections.ShouldBe(sections);
    }

    [Fact]
    public void A_chunk_without_sections_has_an_empty_list()
    {
        DocumentChunk.Create(DocumentId.New(), 0, DocumentBuilder.Owner, "text", _location).Sections.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    public void A_first_section_that_does_not_start_at_zero_is_a_programmer_error(int offset)
    {
        Should.Throw<ArgumentException>(() => ChunkWith(new ChunkSection(offset, _location)));
    }

    [Fact]
    public void Sections_out_of_order_are_a_programmer_error()
    {
        Should.Throw<ArgumentException>(
            () => ChunkWith(new ChunkSection(0, _location), new ChunkSection(3, _location), new ChunkSection(2, _location)));
    }

    [Fact]
    public void Two_sections_at_the_same_offset_are_a_programmer_error()
    {
        Should.Throw<ArgumentException>(() => ChunkWith(new ChunkSection(0, _location), new ChunkSection(0, _location)));
    }

    [Fact]
    public void A_section_offset_beyond_the_text_is_a_programmer_error()
    {
        Should.Throw<ArgumentException>(() => ChunkWith(new ChunkSection(0, _location), new ChunkSection(10, _location)));
    }

    [Fact]
    public void The_last_character_is_a_valid_section_offset()
    {
        ChunkWith(new ChunkSection(0, _location), new ChunkSection(9, _location)).Sections.Count.ShouldBe(2);
    }

    private static DocumentChunk ChunkWith(params ChunkSection[] sections) =>
        DocumentChunk.Create(DocumentId.New(), 0, DocumentBuilder.Owner, "0123456789", _location, sections);
}
