using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Projects;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Plans.GetPlanVersion;

/// <summary>
/// Returns one plan version of a project. VersionNotFound (NotFound) when the project has no such version, also
/// when the project does not exist or is another owner's.
/// </summary>
public sealed class GetPlanVersionHandler(IPlanVersionRepository plans, PlanVersionPresenter presenter)
{
    public async Task<Result<PlanVersionResponse>> HandleAsync(GetPlanVersionQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        StoredPlanVersion? stored = query.ProjectId == Guid.Empty || query.VersionId == Guid.Empty
            ? null
            : await plans.FindAsync(new ProjectId(query.ProjectId), new PlanVersionId(query.VersionId), cancellationToken);

        return stored is null
            ? Result.Failure<PlanVersionResponse>(PlanVersionErrors.VersionNotFound)
            : Result.Success(await presenter.ViewAsync(stored, cancellationToken));
    }
}
