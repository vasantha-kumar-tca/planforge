using ReqMapper.Application.Contracts.Repositories.Documents;
using ReqMapper.Application.Contracts.Repositories.Projects;
using ReqMapper.Application.Helpers.Projects;
using ReqMapper.Application.Models.Projects;
using ReqMapper.Domain.Documents;
using ReqMapper.Domain.Projects;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Services.Projects;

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
