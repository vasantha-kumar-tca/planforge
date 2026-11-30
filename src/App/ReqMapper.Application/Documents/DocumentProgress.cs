using ReqMapper.Domain.Documents;

namespace ReqMapper.Application.Documents;

/// <summary>A document's state at one moment, as published while it is processed.</summary>
/// <param name="DocumentId">The document this state belongs to.</param>
/// <param name="Status">Where the document is in ingestion.</param>
/// <param name="Percent">How much of the file has been read, only while <see cref="DocumentStatus.Extracting"/>; otherwise <see langword="null"/>.</param>
/// <param name="ChunkCount">Set when the document is Ready.</param>
/// <param name="Failure">Set when the document is Failed.</param>
public sealed record DocumentProgress(
    DocumentId DocumentId, DocumentStatus Status, int? Percent, int? ChunkCount, DocumentFailure? Failure)
{
    /// <summary>Ready or Failed: nothing more will be published for this document.</summary>
    public bool IsFinished => Status is DocumentStatus.Ready or DocumentStatus.Failed;

    /// <summary>The client's view of this state.</summary>
    public DocumentProgressEvent ToEvent() => new(
        DocumentId.Value,
        Status.ToString(),
        Percent,
        ChunkCount,
        Failure is null ? null : new DocumentFailureResponse(Failure.Code, Failure.Message));
}
