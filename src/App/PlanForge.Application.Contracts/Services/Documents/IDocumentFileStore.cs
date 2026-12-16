using PlanForge.Domain.Documents;

namespace PlanForge.Application.Contracts.Services.Documents;

/// <summary>Port: where the bytes of uploaded documents are kept, one file per document, named by its ID.</summary>
public interface IDocumentFileStore
{
    /// <summary>Writes the content as the document's file and returns the number of bytes written.</summary>
    Task<long> WriteAsync(DocumentId id, Stream content, CancellationToken cancellationToken);

    /// <summary>Opens the document's file for reading. The caller disposes the stream.</summary>
    Stream OpenRead(DocumentId id);

    /// <summary>
    /// Opens the document's file for reading, or returns <see langword="null"/> when the file or its
    /// folder is missing. Any other I/O problem throws. The caller disposes the stream.
    /// </summary>
    Stream? TryOpenRead(DocumentId id);

    /// <summary>Deletes the document's file. A missing file is fine.</summary>
    Task DeleteAsync(DocumentId id, CancellationToken cancellationToken);
}
