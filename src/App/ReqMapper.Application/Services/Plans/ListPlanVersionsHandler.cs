using ReqMapper.Application.Contracts.Repositories.Plans;
using ReqMapper.Application.Contracts.Repositories.Projects;
using ReqMapper.Application.Helpers.Projects;
using ReqMapper.Application.Models.Plans;
using ReqMapper.Domain.Projects;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Services.Plans;

/// <summary>
/// Lists every version of a project's plan, newest first, with what made each one. The list is empty when the project has
/// no plan yet. A project that does not exist or is another owner's is ProjectNotFound.
/// </summary>
public sealed class ListPlanVersionsHandler(IProjectRepository projects, IPlanVersionRepository plans)
{
    public async Task<Result<PlanVersionListResponse>> HandleAsync(ListPlanVersionsQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        Result<Project> project = await projects.FindAsync(query.ProjectId, cancellationToken);
        if (project.IsFailure)
        {
            return Result.Failure<PlanVersionListResponse>(project.Errors);
        }

        IReadOnlyList<PlanVersionHistoryEntry> versions = await plans.ListAsync(new ProjectId(query.ProjectId), cancellationToken);
        int latest = versions.Count == 0 ? 0 : versions.Max(version => version.Number);

        return Result.Success(new PlanVersionListResponse([.. versions.Select(version => Summarise(version, latest))]));
    }

    private static PlanVersionSummaryResponse Summarise(PlanVersionHistoryEntry version, int latestNumber) =>
        new(
            version.Id.Value,
            version.Number,
            version.CreatedAt,
            version.Origin,
            version.Number == latestNumber,
            version.BasedOnVersionId is null ? null : version.Number - 1,
            version.RestoredFrom?.Number,
            version.EstimateChange is null
                ? null
                : new EstimateChangeResponse(version.EstimateChange.TaskId, version.EstimateChange.FromHours, version.EstimateChange.ToHours),
            version.PinChangeCount,
            version.AppliedSuggestionId);
}
