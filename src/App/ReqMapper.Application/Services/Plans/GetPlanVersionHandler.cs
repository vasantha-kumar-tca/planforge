using ReqMapper.Application.Contracts.Models.Plans;
using ReqMapper.Application.Contracts.Repositories.Plans;
using ReqMapper.Application.Helpers.Plans;
using ReqMapper.Application.Models.Plans;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Projects;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Services.Plans;

/// <summary>
/// Returns one plan version of a project. VersionNotFound (NotFound) when the project has no such version, also
/// when the project does not exist or is another owner's.
/// </summary>
public sealed class GetPlanVersionHandler(IPlanVersionRepository plans, PlanVersionPresenter presenter)
{
    public async Task<Result<PlanVersionResponse>> HandleAsync(GetPlanVersionQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        Result<PlanBreakdownFilter> filter = PlanFilterRequestValidator.Validate(query.Filter);
        if (filter.IsFailure)
        {
            return Result.Failure<PlanVersionResponse>(filter.Errors);
        }

        StoredPlanVersion? stored = query.ProjectId == Guid.Empty || query.VersionId == Guid.Empty
            ? null
            : await plans.FindAsync(new ProjectId(query.ProjectId), new PlanVersionId(query.VersionId), cancellationToken);

        return stored is null
            ? Result.Failure<PlanVersionResponse>(PlanVersionErrors.VersionNotFound)
            : Result.Success(await presenter.ViewAsync(stored, filter.Value, cancellationToken));
    }
}
