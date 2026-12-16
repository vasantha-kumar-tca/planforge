using PlanForge.Agents.Abstractions.BlueprintDiscussion;
using PlanForge.Application.Contracts.Models.BlueprintDiscussion;
using PlanForge.Application.Models.BlueprintDiscussion;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Services.BlueprintDiscussion;

/// <summary>
/// Checks the shape of a discussion request against the configured limits. The conversation lives in the client,
/// so every turn it replays is checked again: the limits hold whatever the client sends. Whether a pending swap
/// names a layer of the blueprint is the handler's check, because it needs the blueprint.
/// </summary>
internal static class DiscussBlueprintValidator
{
    public static IReadOnlyList<ResultError> Validate(DiscussBlueprintCommand command, BlueprintChatLimits limits)
    {
        if (string.IsNullOrWhiteSpace(command.Message))
        {
            return [BlueprintDiscussionErrors.MessageEmpty];
        }

        if (command.Message.Trim().Length > limits.MaxMessageCharacters)
        {
            return [BlueprintDiscussionErrors.MessageTooLong(limits.MaxMessageCharacters)];
        }

        // The new message is one more turn, so a conversation already at the limit cannot ask again.
        if (command.EarlierTurns.Count >= limits.MaxTurns)
        {
            return [BlueprintDiscussionErrors.TooManyTurns(limits.MaxTurns)];
        }

        if (!command.EarlierTurns.All(turn => IsValid(turn, limits)))
        {
            return [BlueprintDiscussionErrors.EarlierTurnInvalid];
        }

        return ArePendingSwapsValid(command.PendingSwaps) ? [] : [BlueprintDiscussionErrors.PendingSwapInvalid];
    }

    private static bool IsValid(BlueprintTurnInput? turn, BlueprintChatLimits limits) =>
        turn is { Message: not null, Answer: not null, ProposedChanges: not null }
        && IsValidText(turn.Message, limits.MaxMessageCharacters)
        && IsValidText(turn.Answer, BlueprintAdviceLimits.MaxAnswerLength)
        && turn.ProposedChanges.Count <= BlueprintAdviceLimits.MaxChanges
        && turn.ProposedChanges.All(IsValid);

    private static bool IsValid(BlueprintChangeInput? change) =>
        change is not null
        && IsValidText(change.Layer, BlueprintAdviceLimits.MaxNameLength)
        && IsValidText(change.Technology, BlueprintAdviceLimits.MaxNameLength)
        && IsValidText(change.SkillName, BlueprintAdviceLimits.MaxNameLength)
        && IsValidText(change.Reason, BlueprintAdviceLimits.MaxReasonLength);

    private static bool ArePendingSwapsValid(IReadOnlyList<PendingSwapInput> swaps)
    {
        HashSet<string> layers = new(StringComparer.OrdinalIgnoreCase);
        return swaps.All(swap =>
            swap is not null
            && IsValidText(swap.Layer, BlueprintAdviceLimits.MaxNameLength)
            && IsValidText(swap.Technology, BlueprintAdviceLimits.MaxNameLength)
            && IsValidText(swap.SkillName, BlueprintAdviceLimits.MaxNameLength)
            && layers.Add(swap.Layer.Trim()));
    }

    private static bool IsValidText(string? text, int maxLength) =>
        !string.IsNullOrWhiteSpace(text) && text.Trim().Length <= maxLength;
}
