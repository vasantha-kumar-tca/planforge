namespace ReqMapper.Domain.Documents;

/// <summary>
/// The ingestion limits. The host reads them from configuration and passes this object to the
/// domain and the use cases, so they hold no limits of their own.
/// </summary>
public sealed record IngestionPolicy
{
    /// <exception cref="ArgumentOutOfRangeException">Unless every value is more than 0.</exception>
    public IngestionPolicy(long maxFileBytes, int maxChunksPerDocument, int maxProcessingAttempts)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(maxFileBytes, 0L);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(maxChunksPerDocument, 0);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(maxProcessingAttempts, 0);

        MaxFileBytes = maxFileBytes;
        MaxChunksPerDocument = maxChunksPerDocument;
        MaxProcessingAttempts = maxProcessingAttempts;
    }

    /// <summary>The largest file or pasted text accepted, in bytes.</summary>
    public long MaxFileBytes { get; }

    /// <summary>The most chunks one document may produce.</summary>
    public int MaxChunksPerDocument { get; }

    /// <summary>How often processing may start (restarts included) before the document fails.</summary>
    public int MaxProcessingAttempts { get; }
}
