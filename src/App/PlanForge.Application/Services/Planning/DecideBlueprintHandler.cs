using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Application.Contracts.Models.Planning;
using PlanForge.Application.Contracts.Repositories.Planning;
using PlanForge.Application.Contracts.Services.Planning;
using PlanForge.Application.Helpers.Planning;
using PlanForge.Application.Models.Planning;
using PlanForge.Domain.Planning;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Services.Planning;

/// <summary>
/// Approves the blueprint of a run that waits for the review. The decision is checked against the stored
/// blueprint (every layer exists; a mandated technology is swapped only when the user confirmed it), the run
/// goes back to Running, and a job that applies the decision is queued. The run is saved before the job is
/// queued. A restart before the job finishes returns the run to the review, and the user approves again.
/// </summary>
public sealed class DecideBlueprintHandler(
    IPlanningRunRepository runs,
    IPlanningJobScheduler scheduler,
    PlanningRunPresenter presenter,
    TimeProvider timeProvider)
{
    public async Task<Result<PlanningRunAccepted>> HandleAsync(DecideBlueprintCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        Result<PlanningRun> found = await runs.FindInProjectAsync(command.ProjectId, command.RunId, cancellationToken);
        if (found.IsFailure)
        {
            return Result.Failure<PlanningRunAccepted>(found.Errors);
        }

        IReadOnlyList<ResultError> invalid = DecideBlueprintValidator.Validate(command);
        if (invalid.Count > 0)
        {
            return Result.Failure<PlanningRunAccepted>(invalid);
        }

        PlanningRun run = found.Value;
        if (run.Status != PlanningRunStatus.AwaitingBlueprintReview)
        {
            return Result.Failure<PlanningRunAccepted>(PlanningRunErrors.RunNotAwaitingReview);
        }

        StoredBlueprint? blueprint = await runs.FindBlueprintAsync(run.Id, cancellationToken);
        if (blueprint is null)
        {
            return Result.Failure<PlanningRunAccepted>(PlanningRunErrors.NoBlueprintYet);
        }

        Result checkedAgainstBlueprint = CheckSwaps(command.Swaps, blueprint.Proposed);
        if (checkedAgainstBlueprint.IsFailure)
        {
            return Result.Failure<PlanningRunAccepted>(checkedAgainstBlueprint.Errors);
        }

        return await ResumeAsync(run, command, cancellationToken);
    }

    private static Result CheckSwaps(IReadOnlyList<BlueprintSwapInput> swaps, TechBlueprint proposed)
    {
        foreach (BlueprintSwapInput swap in swaps)
        {
            TechChoice? choice = proposed.Choices.FirstOrDefault(
                candidate => string.Equals(candidate.Layer, swap.Layer.Trim(), StringComparison.OrdinalIgnoreCase));
            if (choice is null)
            {
                return Result.Failure(PlanningRunErrors.UnknownBlueprintLayer(swap.Layer));
            }

            if (choice.Origin == OriginTag.Mandated && !swap.MandatedSwapConfirmed)
            {
                return Result.Failure(PlanningRunErrors.MandatedSwapNotConfirmed(choice.Layer));
            }
        }

        return Result.Success();
    }

    private async Task<Result<PlanningRunAccepted>> ResumeAsync(
        PlanningRun run, DecideBlueprintCommand command, CancellationToken cancellationToken)
    {
        // The one-running-run rule is checked up front; the index behind TrySaveChangesAsync catches a race.
        if (await runs.HasRunningRunAsync(run.ProjectId, cancellationToken))
        {
            return Result.Failure<PlanningRunAccepted>(PlanningRunErrors.RunAlreadyActive);
        }

        Result resumed = run.ResumeAfterReview(timeProvider.GetUtcNow());
        if (resumed.IsFailure)
        {
            return Result.Failure<PlanningRunAccepted>(resumed.Errors);
        }

        if (!await runs.TrySaveChangesAsync(cancellationToken))
        {
            return Result.Failure<PlanningRunAccepted>(PlanningRunErrors.RunAlreadyActive);
        }

        await presenter.PublishAsync(run, cancellationToken);

        BlueprintDecision decision = new([.. command.Swaps.Select(swap => new ChoiceSwap(
            swap.Layer.Trim(), swap.Technology.Trim(), swap.SkillName.Trim(), swap.MandatedSwapConfirmed))]);
        await scheduler.ScheduleAsync(
            new PlanningJob(run.Id, run.OwnerId, PlanningJobKind.BlueprintDecision, decision), cancellationToken);

        return Result.Success(new PlanningRunAccepted(run.Id.Value));
    }
}
