using PlanForge.Application.Contracts.Models.BlueprintDiscussion;
using PlanForge.Application.Contracts.Models.Planning;
using PlanForge.Application.Contracts.Repositories.Planning;
using PlanForge.Application.Helpers.Planning;
using PlanForge.Application.Models.BlueprintDiscussion;
using PlanForge.Application.Models.Planning;
using PlanForge.Domain.Planning;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Services.Planning;

/// <summary>
/// Returns the blueprint of a run: the proposed one while it waits for the review, the approved one afterwards.
/// While the run awaits the review it also carries the blueprint discussion limits, so the client knows them before the first turn.
/// NotFound for a run that does not exist (also another owner's or another project's); Conflict until a blueprint is proposed.
/// </summary>
public sealed class GetPlanningRunBlueprintHandler(IPlanningRunRepository runs, BlueprintChatLimits limits)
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
            : Result.Success(blueprint.ToResponse(found.Value.Id, DiscussionLimitsFor(found.Value)));
    }

    // The same status the discussion use case requires, so "limits present" means "a turn is accepted now".
    private BlueprintDiscussionLimitsResponse? DiscussionLimitsFor(PlanningRun run) =>
        run.Status == PlanningRunStatus.AwaitingBlueprintReview
            ? new BlueprintDiscussionLimitsResponse(limits.MaxTurns, limits.MaxMessageCharacters)
            : null;
}
