using ReqMapper.Application.Contracts.Models.Planning;
using ReqMapper.Application.Contracts.Repositories.Planning;
using ReqMapper.Application.Helpers.Planning;
using ReqMapper.Application.Models.Planning;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Projects;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Services.Planning;

/// <summary>
/// Returns the project's newest run, so a page can show where planning stands after a reload. NoRunYet
/// (NotFound) when the project has none, also for a project that does not exist or is another owner's.
/// </summary>
public sealed class GetLatestPlanningRunHandler(IPlanningRunRepository runs, PlanningRunPresenter presenter)
{
    public async Task<Result<PlanningRunResponse>> HandleAsync(GetLatestPlanningRunQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        // An empty GUID cannot be an ID, and nothing can have it.
        PlanningRun? run = query.ProjectId == Guid.Empty
            ? null
            : await runs.FindLatestAsync(new ProjectId(query.ProjectId), cancellationToken);

        return run is null
            ? Result.Failure<PlanningRunResponse>(PlanningRunErrors.NoRunYet)
            : Result.Success(await presenter.ViewAsync(run, cancellationToken));
    }
}
