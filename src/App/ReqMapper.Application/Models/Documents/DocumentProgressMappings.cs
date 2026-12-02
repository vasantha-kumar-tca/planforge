using ReqMapper.Application.Contracts.Models.Documents;

namespace ReqMapper.Application.Models.Documents;

/// <summary>Maps a document's progress to the event the Api streams to the client.</summary>
public static class DocumentProgressMappings
{
    /// <summary>The client's view of a document's progress.</summary>
    public static DocumentProgressEvent ToEvent(this DocumentProgress progress) => new(
        progress.DocumentId.Value,
        progress.Status.ToString(),
        progress.Percent,
        progress.ChunkCount,
        progress.Failure is null ? null : new DocumentFailureResponse(progress.Failure.Code, progress.Failure.Message));
}
