using PlanForge.Application.Contracts.Repositories.Documents;
using PlanForge.Application.Contracts.Repositories.Planning;
using PlanForge.Application.Contracts.Services.Documents;
using PlanForge.Application.Helpers.Documents;
using PlanForge.Application.Models.Documents;
using PlanForge.Domain.Documents;
using PlanForge.Domain.Planning;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Services.Documents;

/// <summary>
/// Deletes a document, or returns NotFound (also for another owner's or another project's document),
/// or Conflict while a planning run of the project is running, because the run reads the documents.
/// A document that is still processing is stopped first, so no job writes chunks for a row that is
/// gone, and anyone watching its progress is disconnected after the save. The row goes first (the database removes its chunks with it); the stored file is deleted
/// after the save, so a failed save keeps the file.
/// </summary>
public sealed class DeleteRequirementsDocumentHandler(
    IRequirementsDocumentRepository documents,
    IPlanningRunRepository planningRuns,
    IIngestionCancellation ingestionCancellation,
    IDocumentFileStore fileStore,
    IIngestionProgressPublisher publisher)
{
    public async Task<Result> HandleAsync(DeleteRequirementsDocumentCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        Result<RequirementsDocument> found =
            await documents.FindInProjectAsync(command.ProjectId, command.DocumentId, cancellationToken);
        if (found.IsFailure)
        {
            return Result.Failure(found.Errors);
        }

        RequirementsDocument document = found.Value;
        if (await planningRuns.HasRunningRunAsync(document.ProjectId, cancellationToken))
        {
            return Result.Failure(PlanningRunErrors.DocumentInActiveRun);
        }

        if (!document.IsFinished)
        {
            await ingestionCancellation.StopProcessingAsync(document.Id, cancellationToken);
        }

        documents.Remove(document);
        await documents.SaveChangesAsync(cancellationToken);
        publisher.Close(document.Id);
        await fileStore.DeleteAsync(document.Id, cancellationToken);

        return Result.Success();
    }
}
