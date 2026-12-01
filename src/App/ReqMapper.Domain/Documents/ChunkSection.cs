namespace ReqMapper.Domain.Documents;

/// <summary>
/// Where one merged section begins inside a chunk's text. A chunk can merge small sections from
/// different pages or headings; this keeps each one's own location so a quote can name the right page.
/// </summary>
/// <param name="CharacterOffset">A 0-based index into the chunk's text where the section's text begins.</param>
/// <param name="Location">Where the section is in its document.</param>
public sealed record ChunkSection(int CharacterOffset, SourceLocation Location);
