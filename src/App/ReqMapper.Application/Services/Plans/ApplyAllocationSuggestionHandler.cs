using ReqMapper.Agents.Abstractions.Allocation;
using ReqMapper.Application.Contracts.Models.Plans;
using ReqMapper.Application.Helpers.Plans;
using ReqMapper.Application.Models.Plans;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Services.Plans;

/// <summary>
/// Applies one accepted suggestion from the version's stored commentary: its pins become the user's pins, as one
/// change set, and the plan is allocated again by C#. Nothing the model wrote reaches the allocation except those
/// task and person IDs, which the suggestion checker has already proven to fit. A version without commentary is
/// CommentaryNotAvailable and an unknown or rejected suggestion ID is SuggestionNotFound (both NotFound). Only the
/// latest version can be changed (VersionStale otherwise). The filter only shapes the answer.
/// </summary>
public sealed class ApplyAllocationSuggestionHandler(NextPlanVersionWriter writer)
{
    public async Task<Result<PlanVersionResponse>> HandleAsync(ApplyAllocationSuggestionCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        Result<PlanBreakdownFilter> filter = PlanFilterRequestValidator.Validate(command.Filter);
        if (filter.IsFailure)
        {
            return Result.Failure<PlanVersionResponse>(filter.Errors);
        }

        Result<StoredPlanVersion> stored = await writer.FindAsync(command.ProjectId, command.VersionId, cancellationToken);
        if (stored.IsFailure)
        {
            return Result.Failure<PlanVersionResponse>(stored.Errors);
        }

        Result<AcceptedSuggestion> suggestion = FindSuggestion(stored.Value, command.SuggestionId ?? string.Empty);
        if (suggestion.IsFailure)
        {
            return Result.Failure<PlanVersionResponse>(suggestion.Errors);
        }

        PlanContent content = stored.Value.Content;
        List<PinChange> changes = ChangesOf(suggestion.Value.Change.Pins, content.Pins);
        if (changes.Count == 0)
        {
            return Result.Failure<PlanVersionResponse>(PlanVersionErrors.SuggestionNotFound(suggestion.Value.SuggestionId));
        }

        List<TaskPin> pins =
        [
            .. content.Pins.Where(pin => suggestion.Value.Change.Pins.All(suggested => suggested.TaskId != pin.TaskId)),
            .. suggestion.Value.Change.Pins,
        ];

        return await writer.SaveAsync(
            stored.Value,
            content.Tasks,
            pins,
            (current, now) => current.CreateNextWithPins(changes, suggestion.Value.SuggestionId, now),
            filter.Value,
            cancellationToken);
    }

    private static Result<AcceptedSuggestion> FindSuggestion(StoredPlanVersion stored, string suggestionId)
    {
        if (stored.Commentary is null)
        {
            return Result.Failure<AcceptedSuggestion>(PlanVersionErrors.CommentaryNotAvailable);
        }

        AcceptedSuggestion? found = stored.Commentary.Accepted.FirstOrDefault(
            accepted => string.Equals(accepted.SuggestionId, suggestionId, StringComparison.Ordinal));

        return found is null
            ? Result.Failure<AcceptedSuggestion>(PlanVersionErrors.SuggestionNotFound(suggestionId))
            : Result.Success(found);
    }

    // A suggested pin that repeats the task's existing pin changes nothing, so it is not part of the change set.
    private static List<PinChange> ChangesOf(IReadOnlyList<TaskPin> suggested, IReadOnlyList<TaskPin> existing) =>
    [
        .. suggested
            .Select(pin => new
            {
                pin.TaskId,
                From = existing.FirstOrDefault(current => current.TaskId == pin.TaskId)?.MemberId.Value,
                To = pin.MemberId.Value,
            })
            .Where(change => change.From != change.To)
            .Select(change => new PinChange(change.TaskId, change.From, change.To)),
    ];
}
