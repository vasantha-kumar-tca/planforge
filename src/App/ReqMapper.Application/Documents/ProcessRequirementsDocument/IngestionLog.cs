using Microsoft.Extensions.Logging;

namespace ReqMapper.Application.Documents.ProcessRequirementsDocument;

/// <summary>Log lines of the ingestion use cases: operator detail that the stored failure message leaves out.</summary>
internal static partial class IngestionLog
{
    [LoggerMessage(EventId = 1, Level = LogLevel.Warning,
        Message = "Document {DocumentId} needs more than {MaxChunksPerDocument} chunks and was failed. "
            + "Raise Ingestion:MaxChunksPerDocument to accept documents of this size.")]
    public static partial void TooManyChunks(ILogger logger, Guid documentId, int maxChunksPerDocument);
}
