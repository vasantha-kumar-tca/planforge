using ReqMapper.Application.Contracts.Models.Plans;
using ReqMapper.Application.Contracts.Repositories.ResourcePool;
using ReqMapper.Application.Helpers.Plans;
using ReqMapper.Application.Models.Plans;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.ResourcePool;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Services.Plans;

/// <summary>
/// Compares two versions of a project's plan: the tasks that moved or were re-estimated, the hours per person on each
/// side, and the risks added and removed. A project that does not exist or is another owner's is ProjectNotFound; a
/// version the project does not have is VersionNotFound; comparing a version with itself is CompareSameVersion. The
/// risks are worked out from each version's own stored thresholds and nothing is stored.
/// </summary>
public sealed class ComparePlanVersionsHandler(NextPlanVersionWriter writer, PlanRiskFinder riskFinder, ITeamMemberRepository members)
{
    public async Task<Result<PlanVersionComparisonResponse>> HandleAsync(ComparePlanVersionsQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.FromVersionId == Guid.Empty)
        {
            return Result.Failure<PlanVersionComparisonResponse>(PlanVersionErrors.FromVersionRequired);
        }

        if (query.ToVersionId == Guid.Empty)
        {
            return Result.Failure<PlanVersionComparisonResponse>(PlanVersionErrors.ToVersionRequired);
        }

        Result<StoredPlanVersion> from = await writer.FindAsync(query.ProjectId, query.FromVersionId, cancellationToken);
        if (from.IsFailure)
        {
            return Result.Failure<PlanVersionComparisonResponse>(from.Errors);
        }

        Result<StoredPlanVersion> to = await writer.FindAsync(query.ProjectId, query.ToVersionId, cancellationToken);
        if (to.IsFailure)
        {
            return Result.Failure<PlanVersionComparisonResponse>(to.Errors);
        }

        if (from.Value.Version.Id == to.Value.Version.Id)
        {
            return Result.Failure<PlanVersionComparisonResponse>(PlanVersionErrors.CompareSameVersion);
        }

        IReadOnlyList<TeamMember> team = await members.ListAsync(cancellationToken);
        // Both versions' placeholders are named, so a person added in one version and removed in the next keeps the label.
        Dictionary<Guid, string> names = PlanMemberNameBuilder.Build(PlanMemberNameBuilder.Build(team, from.Value.Content), to.Value.Content);
        PlanVersionChanges changes = PlanVersionComparer.Compare(
            from.Value.Content,
            riskFinder.Find(from.Value.Content),
            to.Value.Content,
            riskFinder.Find(to.Value.Content),
            names);

        return Result.Success(new PlanVersionComparisonResponse(
            from.Value.Version.Id.Value,
            from.Value.Version.Number,
            to.Value.Version.Id.Value,
            to.Value.Version.Number,
            changes.Tasks,
            changes.Members,
            changes.RisksAdded,
            changes.RisksRemoved));
    }
}
