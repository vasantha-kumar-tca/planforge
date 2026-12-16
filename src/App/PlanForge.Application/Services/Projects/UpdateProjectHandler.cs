using PlanForge.Application.Contracts.Repositories.Documents;
using PlanForge.Application.Contracts.Repositories.Projects;
using PlanForge.Application.Helpers.Projects;
using PlanForge.Application.Models.Projects;
using PlanForge.Domain.Documents;
using PlanForge.Domain.Projects;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Services.Projects;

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
