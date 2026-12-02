using ReqMapper.Domain.Documents;

namespace ReqMapper.Application.Contracts.Repositories.Documents;

/// <summary>Port: where the chunks of documents are stored. Only the current owner's chunks are visible.</summary>
public interface IDocumentChunkStore
{
    /// <summary>Saves the chunks in one commit.</summary>
    Task AddRangeAsync(IReadOnlyList<DocumentChunk> chunks, CancellationToken cancellationToken);

    /// <summary>Deletes every chunk of the document. A document without chunks is fine.</summary>
    Task DeleteForDocumentAsync(DocumentId documentId, CancellationToken cancellationToken);
}
