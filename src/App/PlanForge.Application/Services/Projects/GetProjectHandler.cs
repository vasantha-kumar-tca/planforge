using PlanForge.Application.Contracts.Repositories.Documents;
using PlanForge.Application.Contracts.Repositories.Projects;
using PlanForge.Application.Helpers.Projects;
using PlanForge.Application.Models.Projects;
using PlanForge.Domain.Documents;
using PlanForge.Domain.Projects;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Services.Projects;

/// <summary>Returns one project with its documents, or NotFound (also for another owner's project).</summary>
public sealed class GetProjectHandler(IProjectRepository projects, IRequirementsDocumentRepository documents)
{
    public async Task<Result<ProjectDetailResponse>> HandleAsync(
        GetProjectQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        Result<Project> found = await projects.FindAsync(query.ProjectId, cancellationToken);
        if (found.IsFailure)
        {
            return Result.Failure<ProjectDetailResponse>(found.Errors);
        }

        IReadOnlyList<RequirementsDocument> projectDocuments =
            await documents.ListForProjectAsync(found.Value.Id, cancellationToken);

        return Result.Success(found.Value.ToDetail(projectDocuments));
    }
}
