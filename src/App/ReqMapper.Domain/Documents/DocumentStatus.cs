namespace ReqMapper.Domain.Documents;

/// <summary>
/// Where a document is in ingestion: <c>Queued → Checking → Extracting → Chunking → Ready</c>.
/// <see cref="Failed"/> can follow any status except <see cref="Ready"/> and itself.
/// </summary>
public enum DocumentStatus
{
    Queued,
    Checking,
    Extracting,
    Chunking,
    Ready,
    Failed,
}
