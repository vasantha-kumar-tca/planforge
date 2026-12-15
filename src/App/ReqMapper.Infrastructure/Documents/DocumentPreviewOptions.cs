namespace ReqMapper.Infrastructure.Documents;

/// <summary>
/// How much of a document the preview returns, bound from <c>DocumentPreview</c>. The defaults
/// are the numbers; <c>appsettings.json</c> may override them.
/// </summary>
public sealed class DocumentPreviewOptions
{
    public const string SectionName = "DocumentPreview";

    /// <summary>The most blocks (headings, paragraphs, list items, tables) of a Word document.</summary>
    public int MaxWordBlocks { get; init; } = 5000;

    /// <summary>The most characters of a text document.</summary>
    public int MaxTextCharacters { get; init; } = 200_000;
}
