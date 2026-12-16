namespace PlanForge.Infrastructure.Documents;

/// <summary>
/// The document ingestion limits and the data folder, from configuration. Bound from
/// <c>Ingestion</c>. The numbers live in <c>appsettings.json</c> only, so there is one place to read them.
/// </summary>
public sealed class IngestionOptions
{
    public const string SectionName = "Ingestion";

    /// <summary>Where uploaded files are kept. A relative folder is resolved against the content root.</summary>
    public string DataFolder { get; init; } = string.Empty;

    /// <summary>The largest file or pasted text accepted, in bytes.</summary>
    public long MaxFileBytes { get; init; }

    /// <summary>The most chunks one document may produce.</summary>
    public int MaxChunksPerDocument { get; init; }

    /// <summary>The most characters in one chunk (characters, not tokens: ADR 0011).</summary>
    public int ChunkCharacterBudget { get; init; }

    /// <summary>How much of a split section's end is repeated at the start of the next chunk.</summary>
    public int ChunkOverlapCharacters { get; init; }

    /// <summary>How often processing may start (restarts included) before the document fails.</summary>
    public int MaxProcessingAttempts { get; init; }

    /// <summary>The most entries (internal parts) a Word or PowerPoint file may have. At most 65534; see the validator.</summary>
    public int MaxPackageEntries { get; init; }

    /// <summary>The largest part of a Word or PowerPoint file once unpacked, in bytes.</summary>
    public long MaxPackagePartBytes { get; init; }

    /// <summary>The most characters of markup one paragraph, shape or style of a Word or PowerPoint file may have, counted as it is copied. A single text node or attribute value is not bounded by this; see the <c>PartXml</c> remarks.</summary>
    public int MaxPackageElementCharacters { get; init; }

    /// <summary>The average non-whitespace characters per page below which a PDF counts as a scanned image.</summary>
    public int MinPdfCharactersPerPage { get; init; }
}
