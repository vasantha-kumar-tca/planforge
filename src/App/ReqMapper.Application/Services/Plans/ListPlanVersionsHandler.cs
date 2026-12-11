using ReqMapper.Application.Contracts.Repositories.Planning;
using ReqMapper.Application.Contracts.Repositories.Plans;
using ReqMapper.Application.Contracts.Repositories.Projects;
using ReqMapper.Application.Contracts.Repositories.ResourcePool;
using ReqMapper.Application.Helpers.Projects;
using ReqMapper.Application.Helpers.WhatIf;
using ReqMapper.Application.Models.Planning;
using ReqMapper.Application.Models.Plans;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Projects;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Services.Plans;

/// <summary>
/// Lists every version of a project's plan, newest first, with what made each one. The list is empty when the project has
/// no plan yet. A project that does not exist or is another owner's is ProjectNotFound.
/// </summary>
public sealed class ListPlanVersionsHandler(
    IProjectRepository projects, IPlanVersionRepository plans, IPlanningRunRepository runs, ITeamMemberRepository team)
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
        Dictionary<Guid, string> names = await NamesAsync(versions, cancellationToken);
        var scopes = await runs.FindScopesAsync([.. versions.Select(version => version.RunId).Distinct()], cancellationToken);

        return Result.Success(new PlanVersionListResponse(
            [.. versions.Select(version => Summarise(version, latest, names, scopes.GetValueOrDefault(version.RunId) ?? PlanningScope.EntirePool))]));
    }

    // A placeholder is named by the label its What-If change gave it; other people by their team member name now.
    private async Task<Dictionary<Guid, string>> NamesAsync(IReadOnlyList<PlanVersionHistoryEntry> versions, CancellationToken cancellationToken)
    {
        Dictionary<Guid, string> names = (await team.ListAsync(cancellationToken)).ToDictionary(member => member.Id.Value, member => member.Name);
        foreach (WhatIfChange placeholder in versions.SelectMany(version => version.WhatIfChanges).Where(change => change.PlaceholderLabel is not null))
        {
            names[placeholder.MemberId] = placeholder.PlaceholderLabel ?? string.Empty;
        }

        return names;
    }

    private static PlanVersionSummaryResponse Summarise(
        PlanVersionHistoryEntry version, int latestNumber, IReadOnlyDictionary<Guid, string> names, PlanningScope scope) =>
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
            version.AppliedSuggestionId,
            [.. version.WhatIfChanges.Select(change => WhatIfChangeSummaries.Of(change, names))],
            scope.ToResponse());
}
