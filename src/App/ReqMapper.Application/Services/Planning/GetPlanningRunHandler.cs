using ReqMapper.Application.Contracts.Models.Planning;
using ReqMapper.Application.Contracts.Repositories.Planning;
using ReqMapper.Application.Helpers.Planning;
using ReqMapper.Application.Models.Planning;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Services.Planning;

/// <summary>Returns one planning run, or NotFound (also for another owner's or another project's run).</summary>
public sealed class GetPlanningRunHandler(IPlanningRunRepository runs, PlanningRunPresenter presenter)
{
    public async Task<Result<PlanningRunResponse>> HandleAsync(GetPlanningRunQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        Result<PlanningRun> found = await runs.FindInProjectAsync(query.ProjectId, query.RunId, cancellationToken);

        return found.IsSuccess
            ? Result.Success(await presenter.ViewAsync(found.Value, cancellationToken))
            : Result.Failure<PlanningRunResponse>(found.Errors);
    }
}
