using ReqMapper.Domain.Documents;

namespace ReqMapper.Application.Contracts.Services.Documents;

/// <summary>Port: where the bytes of uploaded documents are kept, one file per document, named by its ID.</summary>
public interface IDocumentFileStore
{
    /// <summary>Writes the content as the document's file and returns the number of bytes written.</summary>
    Task<long> WriteAsync(DocumentId id, Stream content, CancellationToken cancellationToken);

    /// <summary>Opens the document's file for reading. The caller disposes the stream.</summary>
    Stream OpenRead(DocumentId id);

    /// <summary>Deletes the document's file. A missing file is fine.</summary>
    Task DeleteAsync(DocumentId id, CancellationToken cancellationToken);
}
