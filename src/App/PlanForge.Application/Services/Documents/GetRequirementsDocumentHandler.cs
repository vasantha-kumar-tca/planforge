using PlanForge.Application.Contracts.Repositories.Documents;
using PlanForge.Application.Helpers.Documents;
using PlanForge.Application.Models.Documents;
using PlanForge.Domain.Documents;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Services.Documents;

/// <summary>Returns one document of a project, or NotFound (also for another owner's or another project's document).</summary>
public sealed class GetRequirementsDocumentHandler(IRequirementsDocumentRepository documents)
{
    public async Task<Result<DocumentResponse>> HandleAsync(
        GetRequirementsDocumentQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        Result<RequirementsDocument> found =
            await documents.FindInProjectAsync(query.ProjectId, query.DocumentId, cancellationToken);

        return found.IsFailure
            ? Result.Failure<DocumentResponse>(found.Errors)
            : Result.Success(found.Value.ToResponse());
    }
}
