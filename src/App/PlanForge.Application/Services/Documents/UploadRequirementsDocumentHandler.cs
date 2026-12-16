using PlanForge.Application.Contracts.Models.Documents;
using PlanForge.Application.Contracts.Repositories.Documents;
using PlanForge.Application.Contracts.Repositories.Projects;
using PlanForge.Application.Contracts.Services.Documents;
using PlanForge.Application.Contracts.Services.Ownership;
using PlanForge.Application.Helpers.Projects;
using PlanForge.Application.Models.Documents;
using PlanForge.Domain.Documents;
using PlanForge.Domain.Projects;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Services.Documents;

/// <summary>
/// Stores an uploaded file or pasted text, records the document as Queued and queues its
/// processing. A file over the size limit or an empty one leaves nothing behind: no row and no file.
/// </summary>
public sealed class UploadRequirementsDocumentHandler(
    IProjectRepository projects,
    IRequirementsDocumentRepository documents,
    IDocumentFileStore fileStore,
    IIngestionJobScheduler scheduler,
    ICurrentUser currentUser,
    IngestionPolicy policy,
    TimeProvider timeProvider)
{
    public async Task<Result<DocumentResponse>> HandleAsync(
        UploadRequirementsDocumentCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        Result<Project> project = await projects.FindAsync(command.ProjectId, cancellationToken);
        if (project.IsFailure)
        {
            return Result.Failure<DocumentResponse>(project.Errors);
        }

        if (command.DeclaredLength > policy.MaxFileBytes)
        {
            return Result.Failure<DocumentResponse>(DocumentErrors.TooLarge(policy.MaxFileBytes));
        }

        Result<RequirementsDocument> stored = await StoreAsync(project.Value.Id, command, cancellationToken);
        if (stored.IsFailure)
        {
            return Result.Failure<DocumentResponse>(stored.Errors);
        }

        await scheduler.ScheduleAsync(new IngestionJob(stored.Value.Id, stored.Value.OwnerId), cancellationToken);

        return Result.Success(stored.Value.ToResponse());
    }

    // The file is written before the row exists, so any way out without a saved row deletes it again.
    private async Task<Result<RequirementsDocument>> StoreAsync(
        ProjectId projectId, UploadRequirementsDocumentCommand command, CancellationToken cancellationToken)
    {
        var id = DocumentId.New();
        bool saved = false;
        try
        {
            Result<long> written = await WriteWithinLimitAsync(id, command.Content, cancellationToken);
            if (written.IsFailure)
            {
                return Result.Failure<RequirementsDocument>(written.Errors);
            }

            RequirementsDocument document = CreateDocument(id, projectId, command.FileName, written.Value);
            documents.Add(document);
            await documents.SaveChangesAsync(cancellationToken);
            saved = true;

            return Result.Success(document);
        }
        finally
        {
            if (!saved)
            {
                // Not the request's token: the cleanup must run even when the client has gone away.
                await fileStore.DeleteAsync(id, CancellationToken.None);
            }
        }
    }

    private async Task<Result<long>> WriteWithinLimitAsync(
        DocumentId id, Stream content, CancellationToken cancellationToken)
    {
        await using var limited = new LimitedReadStream(content, policy.MaxFileBytes);
        long bytesWritten = await fileStore.WriteAsync(id, limited, cancellationToken);

        if (limited.ExceededLimit)
        {
            return Result.Failure<long>(DocumentErrors.TooLarge(policy.MaxFileBytes));
        }

        return bytesWritten == 0
            ? Result.Failure<long>(DocumentErrors.Empty)
            : Result.Success(bytesWritten);
    }

    private RequirementsDocument CreateDocument(DocumentId id, ProjectId projectId, string? fileName, long sizeBytes)
    {
        bool isPasted = string.IsNullOrWhiteSpace(fileName);

        return RequirementsDocument.Create(
            id,
            currentUser.Id,
            projectId,
            isPasted ? DisplayFileName.Pasted : DisplayFileName.Create(fileName),
            isPasted ? DocumentSource.Pasted : DocumentSource.Uploaded,
            sizeBytes,
            timeProvider.GetUtcNow());
    }
}
