using ReqMapper.Application.Documents;
using ReqMapper.Domain.Documents;
using ReqMapper.Domain.Projects;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Projects.DeleteProject;

/// <summary>
/// Deletes a project and its documents, or returns NotFound (also for another owner's project).
/// A document that is still processing is stopped first, so no job writes chunks for a document
/// whose row is gone. The rows go in one save (the database removes the documents and chunks with
/// the project); the stored files are deleted after it, so a failed save keeps every file.
/// </summary>
public sealed class DeleteProjectHandler(
    IProjectRepository projects,
    IRequirementsDocumentRepository documents,
    IIngestionCancellation ingestionCancellation,
    IDocumentFileStore fileStore,
    IIngestionProgressPublisher publisher)
{
    public async Task<Result> HandleAsync(DeleteProjectCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        Result<Project> found = await projects.FindAsync(command.ProjectId, cancellationToken);
        if (found.IsFailure)
        {
            return Result.Failure(found.Errors);
        }

        IReadOnlyList<RequirementsDocument> projectDocuments =
            await documents.ListForProjectAsync(found.Value.Id, cancellationToken);

        await StopUnfinishedDocumentsAsync(projectDocuments, cancellationToken);

        projects.Remove(found.Value);
        await projects.SaveChangesAsync(cancellationToken);

        CloseProgressStreams(projectDocuments);
        await DeleteFilesAsync(projectDocuments, cancellationToken);

        return Result.Success();
    }

    private async Task StopUnfinishedDocumentsAsync(
        IReadOnlyList<RequirementsDocument> projectDocuments, CancellationToken cancellationToken)
    {
        foreach (RequirementsDocument document in projectDocuments.Where(document => !document.IsFinished))
        {
            await ingestionCancellation.StopProcessingAsync(document.Id, cancellationToken);
        }
    }

    private void CloseProgressStreams(IReadOnlyList<RequirementsDocument> projectDocuments)
    {
        foreach (RequirementsDocument document in projectDocuments)
        {
            publisher.Close(document.Id);
        }
    }

    private async Task DeleteFilesAsync(
        IReadOnlyList<RequirementsDocument> projectDocuments, CancellationToken cancellationToken)
    {
        foreach (RequirementsDocument document in projectDocuments)
        {
            await fileStore.DeleteAsync(document.Id, cancellationToken);
        }
    }
}
