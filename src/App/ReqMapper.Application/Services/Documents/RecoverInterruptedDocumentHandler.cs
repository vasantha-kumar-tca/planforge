using ReqMapper.Application.Contracts.Handlers.Documents;
using ReqMapper.Application.Contracts.Models.Documents;
using ReqMapper.Application.Contracts.Repositories.Documents;
using ReqMapper.Application.Contracts.Services.Documents;
using ReqMapper.Application.Models.Documents;
using ReqMapper.Domain.Documents;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Services.Documents;

/// <summary>
/// Handles one document that was unfinished when the host stopped (ADR 0026). It forgets what the
/// earlier run produced, then either queues the document again or, when it has already started
/// <see cref="IngestionPolicy.MaxProcessingAttempts"/> times, marks it Failed. The status is saved
/// before it is published or the job queued. Runs in the document owner's scope.
/// </summary>
public sealed class RecoverInterruptedDocumentHandler(
    IRequirementsDocumentRepository documents,
    IDocumentChunkStore chunks,
    IIngestionJobScheduler scheduler,
    IIngestionProgressPublisher publisher,
    IngestionPolicy policy,
    TimeProvider timeProvider) : IRecoverInterruptedDocumentHandler
{
    public async Task<Result> HandleAsync(RecoverInterruptedDocumentCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        RequirementsDocument? document = await documents.FindAsync(command.DocumentId, cancellationToken);
        if (document is null)
        {
            return Result.Failure(DocumentErrors.DocumentNotFound);
        }

        Result recovered = document.RecoverAfterRestart(policy.MaxProcessingAttempts, timeProvider.GetUtcNow());
        if (recovered.IsFailure)
        {
            return recovered;
        }

        await chunks.DeleteForDocumentAsync(document.Id, cancellationToken);
        await documents.SaveChangesAsync(cancellationToken);
        publisher.Publish(document.ToProgress());

        if (document.Status == DocumentStatus.Queued)
        {
            await scheduler.ScheduleAsync(new IngestionJob(document.Id, document.OwnerId), cancellationToken);
        }

        return Result.Success();
    }
}
