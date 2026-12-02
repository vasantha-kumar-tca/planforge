using ReqMapper.Application.Contracts.Models.Planning;
using ReqMapper.Application.Contracts.Repositories.Planning;
using ReqMapper.Application.Helpers.Planning;
using ReqMapper.Application.Models.Planning;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Services.Planning;

/// <summary>
/// Returns the blueprint of a run: the proposed one while it waits for the review, the approved one afterwards.
/// NotFound for a run that does not exist (also another owner's or another project's); Conflict until a blueprint is proposed.
/// </summary>
public sealed class GetPlanningRunBlueprintHandler(IPlanningRunRepository runs)
{
    public async Task<Result<BlueprintResponse>> HandleAsync(GetPlanningRunBlueprintQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        Result<PlanningRun> found = await runs.FindInProjectAsync(query.ProjectId, query.RunId, cancellationToken);
        if (found.IsFailure)
        {
            return Result.Failure<BlueprintResponse>(found.Errors);
        }

        StoredBlueprint? blueprint = await runs.FindBlueprintAsync(found.Value.Id, cancellationToken);

        return blueprint is null
            ? Result.Failure<BlueprintResponse>(PlanningRunErrors.NoBlueprintYet)
            : Result.Success(blueprint.ToResponse(found.Value.Id));
    }
}
