using ReqMapper.Agents.Abstractions.SwapSuggestions;
using ReqMapper.Application.Contracts.Models.SwapSuggestions;
using ReqMapper.Application.Models.SwapSuggestions;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Services.SwapSuggestions;

/// <summary>
/// Checks the shape of a swap-suggestion request against the configured limits. The conversation lives in the client,
/// so every turn it replays is checked again: the limits hold whatever the client sends.
/// </summary>
internal static class SuggestSwapsValidator
{
    public static IReadOnlyList<ResultError> Validate(SuggestSwapsCommand command, SwapChatLimits limits)
    {
        if (command.Message.Trim().Length > limits.MaxMessageCharacters)
        {
            return [SwapSuggestionErrors.MessageTooLong(limits.MaxMessageCharacters)];
        }

        // The new message is one more turn, so a conversation already at the limit cannot ask again.
        if (command.EarlierTurns.Count >= limits.MaxTurns)
        {
            return [SwapSuggestionErrors.TooManyTurns(limits.MaxTurns)];
        }

        return command.EarlierTurns.All(turn => IsValid(turn, limits)) ? [] : [SwapSuggestionErrors.EarlierTurnInvalid];
    }

    private static bool IsValid(SwapChatTurnInput? turn, SwapChatLimits limits) =>
        turn is { Message: not null, Suggestions: not null }
        && turn.Message.Trim().Length <= limits.MaxMessageCharacters
        && turn.Suggestions.Count <= SwapSuggestionLimits.MaxSuggestions
        && turn.Suggestions.All(IsValid);

    private static bool IsValid(SwapAlternativeInput? alternative) =>
        alternative is not null
        && IsValidText(alternative.Technology, SwapSuggestionLimits.MaxNameLength)
        && IsValidText(alternative.SkillName, SwapSuggestionLimits.MaxNameLength)
        && IsValidText(alternative.Reason, SwapSuggestionLimits.MaxReasonLength);

    private static bool IsValidText(string? text, int maxLength) =>
        !string.IsNullOrWhiteSpace(text) && text.Trim().Length <= maxLength;
}
