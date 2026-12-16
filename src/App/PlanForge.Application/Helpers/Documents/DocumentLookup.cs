using PlanForge.Application.Contracts.Repositories.Documents;
using PlanForge.Domain.Documents;
using PlanForge.Domain.Projects;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Helpers.Documents;

/// <summary>Finds a tracked document by the raw IDs from a request, as a <see cref="Result{T}"/>.</summary>
internal static class DocumentLookup
{
    /// <summary>A document that belongs to another project is reported as not found, like one that does not exist.</summary>
    public static async Task<Result<RequirementsDocument>> FindInProjectAsync(
        this IRequirementsDocumentRepository repository,
        Guid projectId,
        Guid documentId,
        CancellationToken cancellationToken)
    {
        // An empty GUID cannot be an ID, and nothing can have it.
        if (projectId == Guid.Empty || documentId == Guid.Empty)
        {
            return Result.Failure<RequirementsDocument>(DocumentErrors.DocumentNotFound);
        }

        RequirementsDocument? document = await repository.FindAsync(new DocumentId(documentId), cancellationToken);

        return document is null || document.ProjectId != new ProjectId(projectId)
            ? Result.Failure<RequirementsDocument>(DocumentErrors.DocumentNotFound)
            : Result.Success(document);
    }
}
