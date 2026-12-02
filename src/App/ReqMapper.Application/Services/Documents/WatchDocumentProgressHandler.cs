using System.Runtime.CompilerServices;
using ReqMapper.Application.Contracts.Models.Documents;
using ReqMapper.Application.Contracts.Models.Progress;
using ReqMapper.Application.Contracts.Repositories.Documents;
using ReqMapper.Application.Contracts.Services.Documents;
using ReqMapper.Application.Helpers.Documents;
using ReqMapper.Application.Models.Documents;
using ReqMapper.Domain.Documents;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Services.Documents;

/// <summary>
/// Opens a stream of a document's progress: first its saved state, then every new state until it
/// is Ready or Failed. NotFound is returned before any stream exists. The handler subscribes
/// before it reads the saved state, so a change in between is not lost; at worst a state repeats.
/// A state older than the one already sent is dropped, so the client never sees a stage go backwards.
/// The caller must enumerate the stream, which releases the subscription when it ends.
/// </summary>
public sealed class WatchDocumentProgressHandler(
    IRequirementsDocumentRepository documents, IIngestionProgressFeed feed)
{
    public async Task<Result<IAsyncEnumerable<DocumentProgress>>> HandleAsync(
        WatchDocumentProgressQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        // An empty GUID cannot be a DocumentId, and no document can have it.
        if (query.DocumentId == Guid.Empty)
        {
            return Result.Failure<IAsyncEnumerable<DocumentProgress>>(DocumentErrors.DocumentNotFound);
        }

        ProgressSubscription<DocumentProgress> subscription = feed.Subscribe(new DocumentId(query.DocumentId));
        bool handedToStream = false;
        try
        {
            Result<RequirementsDocument> found =
                await documents.FindInProjectAsync(query.ProjectId, query.DocumentId, cancellationToken);
            if (found.IsFailure)
            {
                return Result.Failure<IAsyncEnumerable<DocumentProgress>>(found.Errors);
            }

            handedToStream = true;
            return Result.Success(StreamAsync(found.Value.ToProgress(), subscription, cancellationToken));
        }
        finally
        {
            if (!handedToStream)
            {
                await subscription.DisposeAsync();
            }
        }
    }

    private static async IAsyncEnumerable<DocumentProgress> StreamAsync(
        DocumentProgress snapshot,
        ProgressSubscription<DocumentProgress> subscription,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using (subscription)
        {
            yield return snapshot;
            if (snapshot.IsFinished)
            {
                yield break;
            }

            DocumentStatus latest = snapshot.Status;
            await foreach (DocumentProgress progress in subscription.ReadAllAsync(cancellationToken))
            {
                // Published before the snapshot was read, so the snapshot already includes it.
                if (progress.Status < latest)
                {
                    continue;
                }

                latest = progress.Status;
                yield return progress;
                if (progress.IsFinished)
                {
                    yield break;
                }
            }
        }
    }
}
