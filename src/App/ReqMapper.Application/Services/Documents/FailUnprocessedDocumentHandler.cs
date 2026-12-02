using ReqMapper.Application.Contracts.Handlers.Documents;
using ReqMapper.Application.Contracts.Models.Documents;
using ReqMapper.Application.Contracts.Repositories.Documents;
using ReqMapper.Application.Contracts.Services.Documents;
using ReqMapper.Application.Models.Documents;
using ReqMapper.Domain.Documents;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Services.Documents;

/// <summary>
/// Marks a document Failed with <see cref="DocumentErrors.ProcessingError"/> after processing threw
/// an unexpected exception, and forgets the chunks the run had saved. A document that is gone or
/// already finished is left alone. The status is saved before it is published. Runs in the
/// document owner's scope.
/// </summary>
public sealed class FailUnprocessedDocumentHandler(
    IRequirementsDocumentRepository documents,
    IDocumentChunkStore chunks,
    IIngestionProgressPublisher publisher,
    TimeProvider timeProvider) : IFailUnprocessedDocumentHandler
{
    public async Task<Result> HandleAsync(FailUnprocessedDocumentCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        RequirementsDocument? document = await documents.FindAsync(command.DocumentId, cancellationToken);
        if (document is null || document.IsFinished)
        {
            return Result.Success();
        }

        Result failed = document.Fail(DocumentErrors.ProcessingError, timeProvider.GetUtcNow());
        if (failed.IsFailure)
        {
            return failed;
        }

        await chunks.DeleteForDocumentAsync(document.Id, cancellationToken);
        await documents.SaveChangesAsync(cancellationToken);
        publisher.Publish(document.ToProgress());

        return Result.Success();
    }
}
