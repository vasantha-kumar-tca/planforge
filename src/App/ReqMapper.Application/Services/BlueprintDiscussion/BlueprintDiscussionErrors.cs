using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Services.BlueprintDiscussion;

/// <summary>Every named failure of the blueprint discussion use case. Run and status failures reuse the planning errors.</summary>
public static class BlueprintDiscussionErrors
{
    public const string MessageProperty = "Message";
    public const string EarlierTurnsProperty = "EarlierTurns";
    public const string PendingSwapsProperty = "PendingSwaps";

    public static ResultError MessageEmpty { get; } = new(
        "BlueprintDiscussion.MessageEmpty",
        "Write a question or a request first.",
        ErrorType.Validation,
        MessageProperty);

    public static ResultError MessageTooLong(int maxCharacters) => new(
        "BlueprintDiscussion.MessageTooLong",
        $"A message can have at most {maxCharacters} characters.",
        ErrorType.Validation,
        MessageProperty);

    // BadRequest, not Validation: only a non-validation problem carries the `code` the dialog reads to show its limit-reached state.
    public static ResultError TooManyTurns(int maxTurns) => new(
        "BlueprintDiscussion.TooManyTurns",
        $"A conversation can have at most {maxTurns} messages. Close the dialog and start again.",
        ErrorType.BadRequest);

    public static ResultError EarlierTurnInvalid { get; } = new(
        "BlueprintDiscussion.EarlierTurnInvalid",
        "An earlier message, answer or proposed change is missing, too long, or has too many changes.",
        ErrorType.Validation,
        EarlierTurnsProperty);

    public static ResultError PendingSwapInvalid { get; } = new(
        "BlueprintDiscussion.PendingSwapInvalid",
        "A pending swap names an unknown or repeated layer, or has a missing or too long name.",
        ErrorType.Validation,
        PendingSwapsProperty);

    public static ResultError LlmNotConfigured { get; } = new(
        "BlueprintDiscussion.LlmNotConfigured",
        "Discussing the blueprint needs an AI model, and none is configured. You can still approve or swap by hand.",
        ErrorType.Unavailable);

    public static ResultError LlmUnavailable { get; } = new(
        "BlueprintDiscussion.LlmUnavailable",
        "The AI model did not respond. Try again, or approve or swap by hand.",
        ErrorType.Unavailable);

    public static ResultError InvalidModelResponse { get; } = new(
        "BlueprintDiscussion.InvalidModelResponse",
        "The AI model gave an answer that could not be used. Try again, or approve or swap by hand.",
        ErrorType.Unavailable);
}
