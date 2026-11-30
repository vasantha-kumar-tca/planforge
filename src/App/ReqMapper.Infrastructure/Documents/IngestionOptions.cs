namespace ReqMapper.Infrastructure.Documents;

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
}
