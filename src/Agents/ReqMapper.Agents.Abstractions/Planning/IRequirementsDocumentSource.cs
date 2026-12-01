namespace ReqMapper.Agents.Abstractions.Planning;

/// <summary>
/// A port the host implements: reads the text chunks of a project's documents, in a stable order, a page
/// at a time, so a checkpoint can hold a position instead of the text.
/// </summary>
/// <remarks>
/// Only the documents in <see cref="ProjectRef.DocumentIds"/> are read, in that order. The order of
/// chunks must be the same on every call: by document order, then <see cref="ChunkPosition.ChunkIndex"/>.
/// </remarks>
public interface IRequirementsDocumentSource
{
    /// <summary>Counts every chunk of the project's documents.</summary>
    /// <param name="project">The project and the documents to read.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The total number of chunks.</returns>
    ValueTask<int> CountChunksAsync(ProjectRef project, CancellationToken cancellationToken);

    /// <summary>Reads the chunks that follow a position.</summary>
    /// <param name="project">The project and the documents to read.</param>
    /// <param name="after">Read strictly after this position; use <see cref="ChunkPosition.Start"/> for the first page.</param>
    /// <param name="maxCount">The most chunks to return.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>Up to <paramref name="maxCount"/> chunks in order; fewer means the end was reached.</returns>
    IAsyncEnumerable<RequirementsChunk> ReadChunksAsync(ProjectRef project, ChunkPosition after, int maxCount, CancellationToken cancellationToken);
}
