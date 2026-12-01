namespace ReqMapper.Agents.Abstractions.Planning;

/// <summary>Where one section of a chunk's text begins, and where that section is in its document.</summary>
/// <param name="CharacterOffset">A 0-based index into <see cref="RequirementsChunk.Text"/> where the section's text begins.</param>
/// <param name="Location">Where the section is in its document.</param>
public sealed record SectionStart(int CharacterOffset, SourceLocation Location);
