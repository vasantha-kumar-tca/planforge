using ReqMapper.Application.Contracts.Models.Plans;
using ReqMapper.Application.Contracts.Repositories.Plans;
using ReqMapper.Application.Helpers.Plans;
using ReqMapper.Application.Models.Plans;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Projects;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Services.Plans;

/// <summary>
/// Returns the project's newest plan version, so a page shows the current plan after a reload. NoPlanYet
/// (NotFound) when the project has none, also for a project that does not exist or is another owner's.
/// </summary>
public sealed class GetLatestPlanVersionHandler(IPlanVersionRepository plans, PlanVersionPresenter presenter)
{
    public async Task<Result<PlanVersionResponse>> HandleAsync(GetLatestPlanVersionQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        Result<PlanBreakdownFilter> filter = PlanFilterRequestValidator.Validate(query.Filter);
        if (filter.IsFailure)
        {
            return Result.Failure<PlanVersionResponse>(filter.Errors);
        }

        // An empty GUID cannot be an ID, and nothing can have it.
        StoredPlanVersion? latest = query.ProjectId == Guid.Empty
            ? null
            : await plans.FindLatestAsync(new ProjectId(query.ProjectId), cancellationToken);

        return latest is null
            ? Result.Failure<PlanVersionResponse>(PlanVersionErrors.NoPlanYet)
            : Result.Success(await presenter.ViewAsync(latest, filter.Value, cancellationToken));
    }
}
