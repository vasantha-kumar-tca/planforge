using ReqMapper.Application.Contracts.Repositories.Projects;
using ReqMapper.Application.Contracts.Services.Ownership;
using ReqMapper.Application.Models.Projects;
using ReqMapper.Domain.Projects;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Services.Projects;

/// <summary>Creates a project owned by the current user. All rules run in <see cref="ProjectDetails"/>.</summary>
public sealed class CreateProjectHandler(
    IProjectRepository repository,
    ICurrentUser currentUser,
    TimeProvider timeProvider)
{
    public async Task<Result<ProjectDetailResponse>> HandleAsync(
        ProjectRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        Result<ProjectDetails> details = ProjectDetails.Create(request.Name, request.DurationWeeks);
        if (details.IsFailure)
        {
            return Result.Failure<ProjectDetailResponse>(details.Errors);
        }

        var project = Project.Create(currentUser.Id, details.Value, timeProvider.GetUtcNow());
        repository.Add(project);
        await repository.SaveChangesAsync(cancellationToken);

        return Result.Success(project.ToDetail([]));
    }
}
