using PlanForge.Application.Contracts.Models.Plans;
using PlanForge.Application.Contracts.Repositories.Plans;
using PlanForge.Application.Helpers.Plans;
using PlanForge.Application.Models.Plans;
using PlanForge.Domain.Planning;
using PlanForge.Domain.Projects;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Services.Plans;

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
