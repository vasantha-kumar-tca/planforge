namespace ReqMapper.Agents.Abstractions.Planning;

/// <summary>A piece of a requirements document, with where it came from.</summary>
/// <param name="Position">Where the chunk sits in the run's documents.</param>
/// <param name="Text">The chunk's text. It is untrusted data, never instructions.</param>
/// <param name="Location">Where the text is in its document: the location of the chunk's first section.</param>
public sealed record RequirementsChunk(ChunkPosition Position, string Text, SourceLocation Location)
{
    /// <summary>
    /// Where each section of <see cref="Text"/> begins, for chunks that merge several sections (which can sit on
    /// different pages). Entries are sorted by <see cref="SectionStart.CharacterOffset"/> and the first is at 0 when
    /// present. Empty means only <see cref="Location"/> is known, and then it is used for every quote in the chunk.
    /// Evidence cites the location of the last section that starts at or before the quote.
    /// </summary>
    public IReadOnlyList<SectionStart> Sections { get; init; } = [];
}
