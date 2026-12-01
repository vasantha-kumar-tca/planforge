using ReqMapper.Domain.Ownership;

namespace ReqMapper.Domain.Documents;

/// <summary>
/// One piece of a document's text, with where it came from. Its own entity and not part of
/// <see cref="RequirementsDocument"/>, so loading a document never loads its (up to hundreds of)
/// chunks. It carries its own owner (ADR 0012) so it can be filtered without a join.
/// </summary>
public sealed class DocumentChunk
{
    private DocumentChunk(
        DocumentId documentId, int index, UserId ownerId, string text, SourceLocation location, IReadOnlyList<ChunkSection> sections)
    {
        DocumentId = documentId;
        Index = index;
        OwnerId = ownerId;
        Text = text;
        Location = location;
        Sections = sections;
    }

    // EF Core cannot bind constructor parameters to complex properties, so it needs this
    // constructor and then fills every property. The values are never read before that.
    private DocumentChunk()
    {
        Text = string.Empty;
        Location = new SourceLocation(null, 1, 1);
        Sections = [];
    }

    public DocumentId DocumentId { get; }

    /// <summary>The position in the document, from 0.</summary>
    public int Index { get; }

    public UserId OwnerId { get; }

    public string Text { get; }

    /// <summary>The location of the chunk's first section.</summary>
    public SourceLocation Location { get; }

    /// <summary>
    /// Where each merged section begins in <see cref="Text"/>, sorted by offset. Empty for chunks saved
    /// before sections were recorded; then <see cref="Location"/> is all that is known.
    /// </summary>
    public IReadOnlyList<ChunkSection> Sections { get; private set; }

    /// <summary>
    /// Creates a chunk. <paramref name="sections"/> is empty, or sorted by offset with the first at 0 and
    /// every offset inside <paramref name="text"/>.
    /// </summary>
    /// <param name="documentId">The document it belongs to.</param>
    /// <param name="index">Its position in the document, from 0.</param>
    /// <param name="ownerId">Its owner.</param>
    /// <param name="text">Its text; not blank.</param>
    /// <param name="location">The location of its first section.</param>
    /// <param name="sections">Where each merged section begins; <see langword="null"/> means none recorded.</param>
    public static DocumentChunk Create(
        DocumentId documentId,
        int index,
        UserId ownerId,
        string text,
        SourceLocation location,
        IReadOnlyList<ChunkSection>? sections = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        ArgumentNullException.ThrowIfNull(location);
        if (ownerId == default)
        {
            throw new ArgumentException("A chunk needs an owner.", nameof(ownerId));
        }

        IReadOnlyList<ChunkSection> checkedSections = sections ?? [];
        EnsureSectionsFit(checkedSections, text.Length);

        return new DocumentChunk(documentId, index, ownerId, text, location, [.. checkedSections]);
    }

    private static void EnsureSectionsFit(IReadOnlyList<ChunkSection> sections, int textLength)
    {
        // Starting at -1 makes "the first is at 0" the same rule as "each is after the one before".
        int previousOffset = -1;
        foreach (ChunkSection section in sections)
        {
            int expectedMinimum = previousOffset + 1;
            bool isFirst = previousOffset < 0;
            bool misplaced = isFirst ? section.CharacterOffset != 0 : section.CharacterOffset < expectedMinimum;
            if (misplaced || section.CharacterOffset >= textLength)
            {
                throw new ArgumentException(
                    "Sections must be sorted, the first at offset 0, each inside the text.", nameof(sections));
            }

            previousOffset = section.CharacterOffset;
        }
    }
}
