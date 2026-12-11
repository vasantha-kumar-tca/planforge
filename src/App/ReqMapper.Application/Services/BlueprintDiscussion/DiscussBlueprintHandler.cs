using ReqMapper.Agents.Abstractions.BlueprintDiscussion;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Application.Contracts.Models.BlueprintDiscussion;
using ReqMapper.Application.Contracts.Models.Planning;
using ReqMapper.Application.Contracts.Repositories.Planning;
using ReqMapper.Application.Helpers.Planning;
using ReqMapper.Application.Models.BlueprintDiscussion;
using ReqMapper.Application.Models.Planning;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Services.BlueprintDiscussion;

/// <summary>
/// Answers a question about a blueprint that waits for the review and proposes checked changes, saving nothing.
/// The model proposes; the library cleans its answer and computes holder counts, tags and gaps. C# checks the run,
/// the pending swaps and the conversation limits first. Accepting a change is the client's pending swap; approving
/// goes through the existing decision path.
/// </summary>
public sealed class DiscussBlueprintHandler(IPlanningRunRepository runs, IBlueprintAdvisor advisor, BlueprintChatLimits limits)
{
    public async Task<Result<BlueprintDiscussionResponse>> HandleAsync(DiscussBlueprintCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        Result<PlanningRun> found = await runs.FindInProjectAsync(command.ProjectId, command.RunId, cancellationToken);
        if (found.IsFailure)
        {
            return Result.Failure<BlueprintDiscussionResponse>(found.Errors);
        }

        IReadOnlyList<ResultError> invalid = DiscussBlueprintValidator.Validate(command, limits);
        if (invalid.Count > 0)
        {
            return Result.Failure<BlueprintDiscussionResponse>(invalid);
        }

        PlanningRun run = found.Value;
        if (run.Status != PlanningRunStatus.AwaitingBlueprintReview)
        {
            return Result.Failure<BlueprintDiscussionResponse>(PlanningRunErrors.RunNotAwaitingReview);
        }

        StoredBlueprint? blueprint = await runs.FindBlueprintAsync(run.Id, cancellationToken);
        if (blueprint is null)
        {
            return Result.Failure<BlueprintDiscussionResponse>(PlanningRunErrors.NoBlueprintYet);
        }

        if (!command.PendingSwaps.All(swap => HasLayer(blueprint.Proposed, swap.Layer)))
        {
            return Result.Failure<BlueprintDiscussionResponse>(BlueprintDiscussionErrors.PendingSwapInvalid);
        }

        BlueprintAdvice advice = await advisor.DiscussAsync(RequestFor(command, blueprint.Proposed, run.Scope), cancellationToken);

        ResultError? failure = ToError(advice.Outcome);
        return failure is null
            ? Result.Success(ResponseFor(advice, command))
            : Result.Failure<BlueprintDiscussionResponse>(failure);
    }

    private static bool HasLayer(TechBlueprint proposed, string layer) =>
        proposed.Choices.Any(choice => string.Equals(choice.Layer, layer.Trim(), StringComparison.OrdinalIgnoreCase));

    private static BlueprintDiscussionRequest RequestFor(DiscussBlueprintCommand command, TechBlueprint proposed, PlanningScope scope) =>
        new(
            [.. proposed.Choices.Select(choice => DiscussedChoiceFor(choice, command.PendingSwaps))],
            [.. command.EarlierTurns.Select(turn => new BlueprintDiscussionTurn(
                turn.Message.Trim(),
                turn.Answer.Trim(),
                [.. turn.ProposedChanges.Select(change => new BlueprintChangeIdea(
                    change.Layer.Trim(), change.Technology.Trim(), change.SkillName.Trim(), change.Reason.Trim()))]))],
            command.Message.Trim(),
            scope.ToPoolScope());

    private static DiscussedChoice DiscussedChoiceFor(TechChoice choice, IReadOnlyList<PendingSwapInput> pendingSwaps)
    {
        PendingSwapInput? pending = pendingSwaps.FirstOrDefault(
            swap => string.Equals(swap.Layer.Trim(), choice.Layer, StringComparison.OrdinalIgnoreCase));

        return new DiscussedChoice(
            choice.Layer,
            choice.Technology,
            choice.SkillName,
            choice.Origin,
            choice.PotentialGap,
            choice.Rationale,
            [.. choice.Evidence.Select(evidence => evidence.Quote)],
            pending is null ? null : new PendingChoice(pending.Technology.Trim(), pending.SkillName.Trim()));
    }

    private BlueprintDiscussionResponse ResponseFor(BlueprintAdvice advice, DiscussBlueprintCommand command) =>
        new(
            advice.Answer,
            [.. advice.Changes.Select(change => new ProposedBlueprintChangeResponse(
                change.Layer,
                change.CurrentTechnology,
                change.Technology,
                change.SkillName,
                change.Reason,
                change.PoolHolderCount,
                change.OriginIfAccepted,
                change.PotentialGap))],
            advice.MandatedLayersLeftOut,
            limits.MaxTurns - (command.EarlierTurns.Count + 1),
            limits.MaxMessageCharacters);

    private static ResultError? ToError(BlueprintAdviceOutcome outcome) => outcome switch
    {
        BlueprintAdviceOutcome.Completed => null,
        BlueprintAdviceOutcome.LlmNotConfigured => BlueprintDiscussionErrors.LlmNotConfigured,
        BlueprintAdviceOutcome.LlmUnavailable => BlueprintDiscussionErrors.LlmUnavailable,
        _ => BlueprintDiscussionErrors.InvalidModelResponse,
    };
}
