using ReqMapper.Agents.Abstractions.Planning;

namespace ReqMapper.Agents.Analysis;

/// <summary>
/// Finds the document location of a verified quote inside a chunk that merges several sections: the location
/// of the last <see cref="SectionStart"/> at or before where the quote starts, or the chunk's own location when
/// the chunk lists no sections.
/// </summary>
internal static class SectionLocator
{
    /// <param name="chunk">The chunk the quote was verified in.</param>
    /// <param name="normalisedOffset">Where the quote starts in the white-space-normalised chunk text.</param>
    public static SourceLocation Locate(RequirementsChunk chunk, int normalisedOffset)
    {
        ArgumentNullException.ThrowIfNull(chunk);

        if (chunk.Sections.Count == 0)
        {
            return chunk.Location;
        }

        int originalOffset = WhitespaceNormaliser.OriginalOffset(chunk.Text, normalisedOffset);
        SourceLocation location = chunk.Location;

        foreach (SectionStart section in chunk.Sections)
        {
            if (section.CharacterOffset > originalOffset)
            {
                break;
            }

            location = section.Location;
        }

        return location;
    }
}
