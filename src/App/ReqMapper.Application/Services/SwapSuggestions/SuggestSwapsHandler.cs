using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Agents.Abstractions.SwapSuggestions;
using ReqMapper.Application.Contracts.Models.Planning;
using ReqMapper.Application.Contracts.Models.SwapSuggestions;
using ReqMapper.Application.Contracts.Repositories.Planning;
using ReqMapper.Application.Helpers.Planning;
using ReqMapper.Application.Models.Planning;
using ReqMapper.Application.Models.SwapSuggestions;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Results;
using SwapSuggestionResult = ReqMapper.Agents.Abstractions.SwapSuggestions.SwapSuggestions;

namespace ReqMapper.Application.Services.SwapSuggestions;

/// <summary>
/// Suggests alternatives for one layer of a blueprint that waits for the review, saving nothing. The model proposes;
/// the library cleans its answer and counts the pool holders. C# checks the run, the layer and the conversation limits
/// first. The agent sees the proposed blueprint only: swaps the user has made on other layers are not sent.
/// </summary>
public sealed class SuggestSwapsHandler(IPlanningRunRepository runs, ISwapSuggester suggester, SwapChatLimits limits)
{
    public async Task<Result<SwapSuggestionsResponse>> HandleAsync(SuggestSwapsCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        Result<PlanningRun> found = await runs.FindInProjectAsync(command.ProjectId, command.RunId, cancellationToken);
        if (found.IsFailure)
        {
            return Result.Failure<SwapSuggestionsResponse>(found.Errors);
        }

        IReadOnlyList<ResultError> invalid = SuggestSwapsValidator.Validate(command, limits);
        if (invalid.Count > 0)
        {
            return Result.Failure<SwapSuggestionsResponse>(invalid);
        }

        PlanningRun run = found.Value;
        if (run.Status != PlanningRunStatus.AwaitingBlueprintReview)
        {
            return Result.Failure<SwapSuggestionsResponse>(PlanningRunErrors.RunNotAwaitingReview);
        }

        StoredBlueprint? blueprint = await runs.FindBlueprintAsync(run.Id, cancellationToken);
        if (blueprint is null)
        {
            return Result.Failure<SwapSuggestionsResponse>(PlanningRunErrors.NoBlueprintYet);
        }

        TechChoice? current = blueprint.Proposed.Choices.FirstOrDefault(
            choice => string.Equals(choice.Layer, command.Layer?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (current is null)
        {
            return Result.Failure<SwapSuggestionsResponse>(PlanningRunErrors.UnknownBlueprintLayer(command.Layer ?? string.Empty));
        }

        SwapSuggestionResult answer = await suggester.SuggestAsync(RequestFor(command, current, blueprint.Proposed, run.Scope), cancellationToken);

        ResultError? failure = ToError(answer.Outcome);
        return failure is null
            ? Result.Success(ResponseFor(answer, command))
            : Result.Failure<SwapSuggestionsResponse>(failure);
    }

    private static SwapSuggestionRequest RequestFor(SuggestSwapsCommand command, TechChoice current, TechBlueprint proposed, PlanningScope scope) =>
        new(
            current.Layer,
            current.Technology,
            current.SkillName,
            [.. proposed.Choices.Where(choice => choice != current).Select(choice => new BlueprintLayerChoice(choice.Layer, choice.Technology))],
            [.. proposed.Choices.Where(choice => choice.Origin == OriginTag.Mandated).Select(choice => choice.Technology)],
            [.. command.EarlierTurns.Select(turn => new SwapChatTurn(
                turn.Message.Trim(),
                [.. turn.Suggestions.Select(alternative => new SwapAlternative(
                    alternative.Technology.Trim(), alternative.SkillName.Trim(), alternative.Reason.Trim()))]))],
            command.Message.Trim(),
            scope.ToPoolScope());

    private SwapSuggestionsResponse ResponseFor(SwapSuggestionResult answer, SuggestSwapsCommand command) =>
        new(
            [.. answer.Suggestions.Select(suggestion => new SwapSuggestionResponse(
                suggestion.Technology, suggestion.SkillName, suggestion.Reason, suggestion.PoolHolderCount))],
            limits.MaxTurns - (command.EarlierTurns.Count + 1),
            limits.MaxMessageCharacters);

    private static ResultError? ToError(SwapSuggestionOutcome outcome) => outcome switch
    {
        SwapSuggestionOutcome.Completed => null,
        SwapSuggestionOutcome.LlmNotConfigured => SwapSuggestionErrors.LlmNotConfigured,
        SwapSuggestionOutcome.LlmUnavailable => SwapSuggestionErrors.LlmUnavailable,
        _ => SwapSuggestionErrors.InvalidModelResponse,
    };
}
