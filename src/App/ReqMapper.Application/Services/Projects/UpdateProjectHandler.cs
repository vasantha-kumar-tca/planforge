using ReqMapper.Application.Contracts.Repositories.Documents;
using ReqMapper.Application.Contracts.Repositories.Projects;
using ReqMapper.Application.Helpers.Projects;
using ReqMapper.Application.Models.Projects;
using ReqMapper.Domain.Documents;
using ReqMapper.Domain.Projects;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Services.Projects;

/// <summary>Replaces a project's name and duration. Nothing is saved unless every rule passes.</summary>
public sealed class UpdateProjectHandler(
    IProjectRepository projects,
    IRequirementsDocumentRepository documents,
    TimeProvider timeProvider)
{
    public async Task<Result<ProjectDetailResponse>> HandleAsync(
        UpdateProjectCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(command.Request);

        Result<Project> found = await projects.FindAsync(command.ProjectId, cancellationToken);
        if (found.IsFailure)
        {
            return Result.Failure<ProjectDetailResponse>(found.Errors);
        }

        Result<ProjectDetails> details = ProjectDetails.Create(command.Request.Name, command.Request.DurationWeeks);
        if (details.IsFailure)
        {
            return Result.Failure<ProjectDetailResponse>(details.Errors);
        }

        found.Value.Update(details.Value, timeProvider.GetUtcNow());
        await projects.SaveChangesAsync(cancellationToken);

        IReadOnlyList<RequirementsDocument> projectDocuments =
            await documents.ListForProjectAsync(found.Value.Id, cancellationToken);

        return Result.Success(found.Value.ToDetail(projectDocuments));
    }
}
