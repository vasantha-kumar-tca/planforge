using ReqMapper.Domain.Documents;
using ReqMapper.Domain.Tests.TestData;

namespace ReqMapper.Domain.Tests.Documents;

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
}
