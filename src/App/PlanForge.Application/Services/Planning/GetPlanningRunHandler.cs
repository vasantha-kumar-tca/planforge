using PlanForge.Application.Contracts.Models.Planning;
using PlanForge.Application.Contracts.Repositories.Planning;
using PlanForge.Application.Helpers.Planning;
using PlanForge.Application.Models.Planning;
using PlanForge.Domain.Planning;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Services.Planning;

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
