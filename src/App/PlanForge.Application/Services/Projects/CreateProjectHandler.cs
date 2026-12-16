using PlanForge.Application.Contracts.Repositories.Projects;
using PlanForge.Application.Contracts.Services.Ownership;
using PlanForge.Application.Models.Projects;
using PlanForge.Domain.Projects;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Services.Projects;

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
