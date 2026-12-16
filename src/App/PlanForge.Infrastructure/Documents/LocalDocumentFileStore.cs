using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using PlanForge.Application.Contracts.Services.Documents;
using PlanForge.Domain.Documents;

namespace PlanForge.Infrastructure.Documents;

/// <summary>
/// Keeps each document's bytes in one file, <c>&lt;DataFolder&gt;/documents/&lt;documentId&gt;</c>. The
/// name is the ID, never the user's file name, so no path can come from user input.
/// </summary>
public sealed class LocalDocumentFileStore : IDocumentFileStore
{
    private const string DocumentsFolderName = "documents";
    private const int BufferSize = 81_920;

    private readonly string _documentsFolder;

    public LocalDocumentFileStore(IOptions<IngestionOptions> options, IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(environment);

        string dataFolder = Path.GetFullPath(options.Value.DataFolder, environment.ContentRootPath);
        _documentsFolder = Path.Combine(dataFolder, DocumentsFolderName);
    }

    public async Task<long> WriteAsync(DocumentId id, Stream content, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);

        Directory.CreateDirectory(_documentsFolder);

        await using var file = new FileStream(
            PathOf(id), FileMode.Create, FileAccess.Write, FileShare.None, bufferSize: BufferSize, useAsync: true);
        await content.CopyToAsync(file, cancellationToken);
        await file.FlushAsync(cancellationToken);

        return file.Length;
    }

    // Delete is shared so removing a document never waits for a reader on Windows.
    public Stream OpenRead(DocumentId id) =>
        new FileStream(PathOf(id), FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, bufferSize: BufferSize, useAsync: true);

    public Stream? TryOpenRead(DocumentId id)
    {
        try
        {
            return OpenRead(id);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    public Task DeleteAsync(DocumentId id, CancellationToken cancellationToken)
    {
        // Checked first because File.Delete throws when the folder itself is missing.
        string path = PathOf(id);
        if (File.Exists(path))
        {
            File.Delete(path);
        }

        return Task.CompletedTask;
    }

    /// <summary>The IDs of the stored files, to find the ones no document refers to. Files with other names are not ours and are ignored.</summary>
    public IReadOnlyList<DocumentId> ListStoredDocumentIds()
    {
        if (!Directory.Exists(_documentsFolder))
        {
            return [];
        }

        List<DocumentId> ids = [];
        foreach (string path in Directory.EnumerateFiles(_documentsFolder))
        {
            if (Guid.TryParse(Path.GetFileName(path), out Guid id))
            {
                ids.Add(new DocumentId(id));
            }
        }

        return ids;
    }

    private string PathOf(DocumentId id) => Path.Combine(_documentsFolder, id.Value.ToString());
}
