using ReqMapper.Domain.Ownership;

namespace ReqMapper.Domain.Documents;

/// <summary>
/// One piece of a document's text, with where it came from. Its own entity and not part of
/// <see cref="RequirementsDocument"/>, so loading a document never loads its (up to hundreds of)
/// chunks. It carries its own owner (ADR 0012) so it can be filtered without a join.
/// </summary>
public sealed class DocumentChunk
{
    private DocumentChunk(DocumentId documentId, int index, UserId ownerId, string text, SourceLocation location)
    {
        DocumentId = documentId;
        Index = index;
        OwnerId = ownerId;
        Text = text;
        Location = location;
    }

    // EF Core cannot bind constructor parameters to complex properties, so it needs this
    // constructor and then fills every property. The values are never read before that.
    private DocumentChunk()
    {
        Text = string.Empty;
        Location = new SourceLocation(null, 1, 1);
    }

    public DocumentId DocumentId { get; }

    /// <summary>The position in the document, from 0.</summary>
    public int Index { get; }

    public UserId OwnerId { get; }

    public string Text { get; }

    public SourceLocation Location { get; }

    public static DocumentChunk Create(
        DocumentId documentId, int index, UserId ownerId, string text, SourceLocation location)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        ArgumentNullException.ThrowIfNull(location);
        if (ownerId == default)
        {
            throw new ArgumentException("A chunk needs an owner.", nameof(ownerId));
        }

        return new DocumentChunk(documentId, index, ownerId, text, location);
    }
}
