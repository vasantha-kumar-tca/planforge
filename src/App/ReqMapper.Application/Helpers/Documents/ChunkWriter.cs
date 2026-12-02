using ReqMapper.Application.Contracts.Repositories.Documents;
using ReqMapper.Application.Helpers.Documents.Chunking;
using ReqMapper.Domain.Documents;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Helpers.Documents;

/// <summary>
/// Numbers a document's chunks and saves them in batches, stopping at the chunk limit. Used for one
/// document. The chunk that would be one over the limit is not saved.
/// </summary>
internal sealed class ChunkWriter(IDocumentChunkStore store, RequirementsDocument document, int maxChunks)
{
    private const int BatchSize = 50;

    private readonly List<DocumentChunk> _batch = [];

    /// <summary>How many chunks have been accepted so far.</summary>
    public int Count { get; private set; }

    public bool ExceededLimit { get; private set; }

    public async Task<Result> AddAsync(IReadOnlyList<ChunkDraft> drafts, CancellationToken cancellationToken)
    {
        foreach (ChunkDraft draft in drafts)
        {
            if (Count == maxChunks)
            {
                ExceededLimit = true;
                return Result.Failure(DocumentErrors.TooManyChunks(maxChunks));
            }

            _batch.Add(DocumentChunk.Create(document.Id, Count, document.OwnerId, draft.Text, draft.Location, draft.Sections));
            Count++;

            if (_batch.Count == BatchSize)
            {
                await FlushAsync(cancellationToken);
            }
        }

        return Result.Success();
    }

    /// <summary>Saves the chunks still waiting for a full batch.</summary>
    public async Task FlushAsync(CancellationToken cancellationToken)
    {
        if (_batch.Count == 0)
        {
            return;
        }

        await store.AddRangeAsync([.. _batch], cancellationToken);
        _batch.Clear();
    }
}
