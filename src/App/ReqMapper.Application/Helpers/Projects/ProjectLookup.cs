using ReqMapper.Application.Contracts.Repositories.Projects;
using ReqMapper.Domain.Projects;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Helpers.Projects;

/// <summary>Finds a tracked project by the raw ID from a request, as a <see cref="Result{T}"/>.</summary>
internal static class ProjectLookup
{
    public static async Task<Result<Project>> FindAsync(
        this IProjectRepository repository, Guid projectId, CancellationToken cancellationToken)
    {
        // An empty GUID cannot be a ProjectId, and no project can have it.
        if (projectId == Guid.Empty)
        {
            return Result.Failure<Project>(ProjectErrors.ProjectNotFound);
        }

        Project? project = await repository.FindAsync(new ProjectId(projectId), cancellationToken);

        return project is null
            ? Result.Failure<Project>(ProjectErrors.ProjectNotFound)
            : Result.Success(project);
    }
}
