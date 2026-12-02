using ReqMapper.Application.Contracts.Models.Documents;
using ReqMapper.Domain.Documents;

namespace ReqMapper.Application.Models.Documents;

/// <summary>Maps documents to their response DTOs.</summary>
internal static class DocumentMappings
{
    public static DocumentResponse ToResponse(this RequirementsDocument document) => new(
        document.Id.Value,
        document.ProjectId.Value,
        document.DisplayFileName.Value,
        document.Source.ToString(),
        document.Format?.ToString(),
        document.SizeBytes,
        document.Status.ToString(),
        document.ProcessingAttempts,
        document.ChunkCount,
        document.Failure is null ? null : new DocumentFailureResponse(document.Failure.Code, document.Failure.Message),
        document.CreatedAt,
        document.UpdatedAt);

    /// <summary>The document's saved state as a progress event. Percent is not stored, so it is empty.</summary>
    public static DocumentProgress ToProgress(this RequirementsDocument document) =>
        new(document.Id, document.Status, null, document.ChunkCount, document.Failure);
}
